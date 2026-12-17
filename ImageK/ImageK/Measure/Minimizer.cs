using System;
using System.Collections.Generic;
using System.Threading;

namespace ImageK.Measure
{
    /** Minimizer based on Nelder-Mead simplex method (also known as polytope method),
     *  including the 'outside contraction' as described in Lagarias et al., SIAM J. Optim. 9, 112-147 (1998).
     */
    public class Minimizer
    {
        public const int SUCCESS = 0;
        public const int INITIALIZATION_FAILURE = 1;
        public const int ABORTED = 2;
        public const int REINITIALIZATION_FAILURE = 3;
        public const int MAX_ITERATIONS_EXCEEDED = 4;
        public const int MAX_RESTARTS_EXCEEDED = 5;

        public static readonly string[] STATUS_STRING =
        {
            "Success",
            "Initialization failure; no result",
            "Aborted",
            "Re-initialization failure (inaccurate result?)",
            "Max. no. of iterations reached (inaccurate result?)",
            "Max. no. of restarts reached (inaccurate result?)"
        };

        private const double C_REFLECTION = 1.0;
        private const double C_CONTRACTION = 0.5;
        private const double C_EXPANSION = 2.0;
        private const double C_SHRINK = 0.5;
        private const int ITER_FACTOR = 750;
        private const int WORST = 0, NEXT_WORST = 1, BEST = 2;

        private int numParams;
        private int numVertices;
        private int numExtraArrayElements;
        private UserFunction userFunction;
        private double maxRelError = 1e-10;
        private double maxAbsError = 1e-100;
        private double[] paramResolutions;
        private int maxIter;
        private int totalNumIter;
        private int numCompletedMinimizations;
        private int maxRestarts = 2;
        private int randomSeed;
        private bool useSingleThread = Environment.ProcessorCount <= 1;
        private volatile int status;
        private volatile bool wasInitialized;
        private double[] result;
        private List<double[]> resultsVector;
        private string ijStatusString;
        private bool checkEscape;
        private int nextIterationForStatus = 10;
        private long startTime;

        public void setFunction(UserFunction userFunction, int numParams)
        {
            if (maxIter <= 0)
            {
                maxIter = ITER_FACTOR * numParams * numParams;
                if (maxRestarts > 0)
                    maxIter *= 2;
            }
            this.userFunction = userFunction;
            this.numParams = numParams;
            numVertices = numParams + 1;
        }

        public int minimize(double[] initialParams, double[] initialParamVariations)
        {
            status = SUCCESS;
            totalNumIter = 0;
            numCompletedMinimizations = 0;
            wasInitialized = false;
            result = null;
            startTime = 0;
            resultsVector = new List<double[]>();
            int maxLoopCount = maxRestarts + 1;
            if (useSingleThread) maxLoopCount *= 2;
            for (int i = 0; i < maxLoopCount; i++)
            {
                Thread secondThread = null;
                if (maxRestarts > 0 && !useSingleThread)
                {
                    int seed = randomSeed + 1000000 + i;
                    secondThread = new Thread(() => minimizeOnce(initialParams, initialParamVariations, seed))
                    {
                        Name = "Minimizer-1",
                        IsBackground = true
                    };
                    secondThread.Start();
                }
                minimizeOnce(initialParams, initialParamVariations, randomSeed + i);
                secondThread?.Join();

                if (resultsVector.Count == 0 && result == null)
                    return status;
                if (result == null && resultsVector.Count > 0)
                    result = resultsVector[0];
                foreach (double[] r in resultsVector)
                {
                    if (value(r) < value(result))
                        result = r;
                }
                if (status != SUCCESS && status != REINITIALIZATION_FAILURE && status != MAX_ITERATIONS_EXCEEDED)
                    return status;
                if (totalNumIter >= maxIter)
                    return MAX_ITERATIONS_EXCEEDED;
                for (int ir = 0; ir < resultsVector.Count; ir++)
                {
                    if (!belowErrorLimit(value(resultsVector[ir]), value(result), 1.0))
                    {
                        resultsVector.RemoveAt(ir);
                        ir--;
                    }
                }
                if (resultsVector.Count >= 2)
                    return SUCCESS;
            }
            if (ijStatusString != null)
                IJ.ShowStatus("");
            return maxRestarts > 0 ? MAX_RESTARTS_EXCEEDED : status;
        }

        public int minimizeOnce(double[] initialParams, double[] initialParamVariations)
        {
            status = SUCCESS;
            resultsVector = null;
            minimizeOnce(initialParams, initialParamVariations, randomSeed);
            return status;
        }

        public double[] getParams()
        {
            if (result == null)
            {
                result = new double[numParams + 1 + numExtraArrayElements];
                Array.Fill(result, double.NaN);
            }
            return result;
        }

        public double getFunctionValue()
        {
            if (result == null)
            {
                result = new double[numParams + 1];
                Array.Fill(result, double.NaN);
            }
            return value(result);
        }

        public int getIterations() => totalNumIter;

        public void setMaxIterations(int x) => maxIter = x;

        public int getMaxIterations() => maxIter;

        public void setMaxRestarts(int n) => maxRestarts = n;

        public int getMaxRestarts() => maxRestarts;

        public int getCompletedMinimizations() => numCompletedMinimizations;

        public void setRandomSeed(int n) => randomSeed = n;

        public void setMaxError(double maxRelError) => this.maxRelError = maxRelError;

        public void setMaxError(double maxRelError, double maxAbsError)
        {
            this.maxRelError = maxRelError;
            this.maxAbsError = maxAbsError;
        }

        public void setParamResolutions(double[] paramResolutions) => this.paramResolutions = paramResolutions;

        public void setMaximumThreads(int numThreads) => useSingleThread = numThreads <= 1;

        public void abort() => status = ABORTED;

        public void setStatusAndEsc(string ijStatusString, bool checkEscape)
        {
            this.ijStatusString = ijStatusString;
            this.checkEscape = checkEscape;
        }

        public void setExtraArrayElements(int numExtraArrayElements) => this.numExtraArrayElements = numExtraArrayElements;

        private void minimizeOnce(double[] initialParams, double[] initialParamVariations, int seed)
        {
            Random random = new Random(seed);
            double[][] simp = makeSimplex(initialParams, initialParamVariations, random);
            if (simp == null)
            {
                status = wasInitialized ? REINITIALIZATION_FAILURE : INITIALIZATION_FAILURE;
                return;
            }
            wasInitialized = true;
            if (startTime == 0)
                startTime = Environment.TickCount64;
            int bestVertexNumber = minimize(simp);
            double bestValueSoFar = value(simp[bestVertexNumber]);
            bool reinitialisationFailure = false;
            while (status == SUCCESS || status == REINITIALIZATION_FAILURE)
            {
                double[] paramVariations = makeNewParamVariations(simp, bestVertexNumber, initialParams, initialParamVariations);
                if (!reInitializeSimplex(simp, bestVertexNumber, paramVariations, random))
                {
                    reinitialisationFailure = true;
                    break;
                }
                bestVertexNumber = minimize(simp);
                if (belowErrorLimit(value(simp[bestVertexNumber]), bestValueSoFar, 2.0))
                    break;
                bestValueSoFar = value(simp[bestVertexNumber]);
            }
            if (reinitialisationFailure)
                status = REINITIALIZATION_FAILURE;
            else if (status == SUCCESS || status == REINITIALIZATION_FAILURE)
                Interlocked.Increment(ref numCompletedMinimizations);

            if (resultsVector != null)
            {
                lock (resultsVector)
                {
                    resultsVector.Add(simp[bestVertexNumber]);
                }
            }
            else
                result = simp[bestVertexNumber];
        }

        private void performSimplexStep(double[][] simp, int worst, int nextWorst, int best, double[] center, double[] reflected, double[] secondTry)
        {
            getCenter(simp, worst, center);
            getVertexAndEvaluate(center, simp[worst], -C_REFLECTION, reflected);
            if (value(reflected) <= value(simp[best]))
            {
                getVertexAndEvaluate(center, simp[worst], -C_EXPANSION, secondTry);
                if (value(secondTry) <= value(reflected))
                {
                    copyVertex(secondTry, simp[worst]);
                    return;
                }
            }
            if (value(reflected) < value(simp[nextWorst]))
            {
                copyVertex(reflected, simp[worst]);
                return;
            }
            if (value(reflected) < value(simp[worst]))
            {
                getVertexAndEvaluate(center, simp[worst], -C_CONTRACTION, secondTry);
                if (value(secondTry) <= value(reflected))
                {
                    copyVertex(secondTry, simp[worst]);
                    return;
                }
            }
            else if (value(reflected) > value(simp[worst]) || double.IsNaN(value(reflected)))
            {
                getVertexAndEvaluate(center, simp[worst], C_CONTRACTION, secondTry);
                if (value(secondTry) < value(simp[worst]))
                {
                    copyVertex(secondTry, simp[worst]);
                    return;
                }
            }
            shrinkSimplexAndEvaluate(simp, best);
        }

        private int minimize(double[][] simp)
        {
            int[] worstNextBestArray = new int[3];
            int len = numParams + 1 + numExtraArrayElements;
            double[] center = new double[len];
            double[] reflected = new double[len];
            double[] secondTry = new double[len];

            order(simp, worstNextBestArray);
            int worst = worstNextBestArray[WORST];
            int nextWorst = worstNextBestArray[NEXT_WORST];
            int best = worstNextBestArray[BEST];

            int thisNumIter = 0;
            while (true)
            {
                int curTotal = Interlocked.Increment(ref totalNumIter);
                thisNumIter++;
                performSimplexStep(simp, worst, nextWorst, best, center, reflected, secondTry);

                bool checkParamResolution = paramResolutions != null && belowResolutionLimit(simp[worst], simp[best]);
                order(simp, worstNextBestArray);
                worst = worstNextBestArray[WORST];
                nextWorst = worstNextBestArray[NEXT_WORST];
                best = worstNextBestArray[BEST];

                if (checkParamResolution && belowResolutionLimit(simp, best))
                    break;
                if (belowErrorLimit(value(simp[best]), value(simp[worst]), 4.0))
                {
                    getCenter(simp, -1, secondTry);
                    evaluate(secondTry);
                    if (value(secondTry) < value(simp[best]))
                        copyVertex(secondTry, simp[best]);
                }
                if (belowErrorLimit(value(simp[best]), value(simp[worst]), 4.0))
                    break;
                if (curTotal > maxIter || thisNumIter > 4 * (maxIter / 10))
                    status = MAX_ITERATIONS_EXCEEDED;
                if (status != SUCCESS)
                    break;
                if ((ijStatusString != null || checkEscape) && curTotal > nextIterationForStatus)
                {
                    long time = Environment.TickCount64;
                    nextIterationForStatus = curTotal + (int)(curTotal * 500L / (Math.Max(0L, time - startTime) + 1L));
                    if (time - startTime > 1000L)
                    {
                        if (checkEscape && IJ.escapePressed())
                        {
                            status = ABORTED;
                            IJ.resetEscape();
                            IJ.ShowStatus(ijStatusString + " ABORTED");
                            break;
                        }
                        if (ijStatusString != null)
                        {
                            string statusString = ijStatusString + curTotal + " (" + maxIter + " max)";
                            if (checkEscape) statusString += " ESC to stop";
                            IJ.ShowStatus(statusString);
                        }
                    }
                }
            }
            return best;
        }

        private void getVertexAndEvaluate(double[] center, double[] worstVertex, double howFar, double[] newVertex)
        {
            for (int i = 0; i < numParams; i++)
                newVertex[i] = (1.0 - howFar) * center[i] + howFar * worstVertex[i];
            evaluate(newVertex);
        }

        private void getCenter(double[][] simp, int excludeVertex, double[] center)
        {
            Array.Fill(center, 0.0);
            int nV = 0;
            for (int v = 0; v < numVertices; v++)
            {
                if (v != excludeVertex)
                {
                    for (int i = 0; i < numParams; i++)
                        center[i] += simp[v][i];
                    nV++;
                }
            }
            double norm = 1.0 / nV;
            for (int i = 0; i < numParams; i++)
                center[i] *= norm;
        }

        private void shrinkSimplexAndEvaluate(double[][] simp, int best)
        {
            for (int v = 0; v < numVertices; v++)
            {
                if (v != best)
                {
                    for (int i = 0; i < numParams; i++)
                        simp[v][i] = C_SHRINK * simp[v][i] + (1.0 - C_SHRINK) * simp[best][i];
                    evaluate(simp[v]);
                }
            }
        }

        private bool belowErrorLimit(double highest, double lowest, double sensitivity)
        {
            double absError = sensitivity * Math.Abs(highest - lowest);
            double relError = absError / (Math.Max(Math.Abs(highest), Math.Abs(lowest)) + 1e-100);
            return relError < maxRelError || absError < maxAbsError;
        }

        private double[][] makeSimplex(double[] initialParams, double[] initialParamVariations, Random random)
        {
            double[][] simp = new double[numVertices][];
            for (int v = 0; v < numVertices; v++)
                simp[v] = new double[numParams + 1 + numExtraArrayElements];

            if (initialParams != null)
                Array.Copy(initialParams, 0, simp[0], 0, Math.Min(initialParams.Length, numParams));
            evaluate(simp[0]);
            if (double.IsNaN(value(simp[0])))
                findValidInitialParams(simp[0], initialParamVariations, random);
            if (double.IsNaN(value(simp[0])))
                return null;
            if (initializeSimplex(simp, initialParamVariations, random))
                return simp;
            return null;
        }

        private bool belowResolutionLimit(double[][] simp, int best)
        {
            for (int v = 0; v < numVertices; v++)
            {
                if (v != best && !belowResolutionLimit(simp[v], simp[best]))
                    return false;
            }
            return true;
        }

        private bool belowResolutionLimit(double[] vertex1, double[] vertex2)
        {
            for (int i = 0; i < numParams; i++)
            {
                if (Math.Abs(vertex1[i] - vertex2[i]) >= paramResolutions[i])
                    return false;
            }
            return true;
        }

        private void findValidInitialParams(double[] pars, double[] initialParamVariations, Random random)
        {
            int maxAttempts = 50 * numParams * numParams;
            double rangeMultiplyLog = Math.Log(1e20) / Math.Max(1, maxAttempts - 1);
            double[] firstParams = new double[numParams];
            double[] variations = new double[numParams];
            for (int i = 0; i < numParams; i++)
            {
                firstParams[i] = double.IsNaN(pars[i]) ? 0 : pars[i];
                variations[i] = initialParamVariations != null && i < initialParamVariations.Length
                    ? initialParamVariations[i]
                    : 0.1 * firstParams[i];
                if (double.IsNaN(variations[i]) || Math.Abs(variations[i]) < 1e-10 || Math.Abs(variations[i]) > 1e10)
                    variations[i] = 0.1;
            }
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                for (int i = 0; i < numParams; i++)
                {
                    double multiplier = attempt < maxAttempts / 10 ? 1.0 :
                        Math.Exp(rangeMultiplyLog * attempt * 2.0 * (random.NextDouble() - 0.5));
                    pars[i] = multiplier * (firstParams[i] + 2.0 * (random.NextDouble() - 0.5) * variations[i]);
                }
                evaluate(pars);
                if (!double.IsNaN(value(pars)))
                    return;
            }
        }

        private bool reInitializeSimplex(double[][] simp, int bestVertexNumber, double[] paramVariations, Random random)
        {
            if (bestVertexNumber != 0)
            {
                double[] swap = simp[0];
                simp[0] = simp[bestVertexNumber];
                simp[bestVertexNumber] = swap;
            }
            return initializeSimplex(simp, paramVariations, random);
        }

        private bool initializeSimplex(double[][] simp, double[] paramVariations, Random random)
        {
            double[] variations = new double[numParams];
            for (int i = 0; i < numParams; i++)
            {
                double range = paramVariations != null && i < paramVariations.Length
                    ? paramVariations[i]
                    : 0.1 * Math.Abs(simp[0][i]);
                if (range < 1e-100 || double.IsNaN(range))
                    range = 0.01;
                if (simp[0][i] != 0 && Math.Abs(range / simp[0][i]) < 1e-10)
                    range = Math.Abs(simp[0][i] * 1e-10);
                variations[i] = range;
            }
            int maxAttempts = 100 * numParams;
            for (int v = 1; v < numVertices; v++)
            {
                int numTries = 0;
                do
                {
                    if (numTries++ > maxAttempts)
                        return false;
                    for (int i = 0; i < numParams; i++)
                        simp[v][i] = 2.0 * (float)random.NextDouble() - 1.0;
                    if (numTries < maxAttempts / 3)
                    {
                        for (int v2 = 1; v2 < v; v2++)
                        {
                            double lengthSqr = 0;
                            double innerProduct = 0;
                            for (int i = 0; i < numParams; i++)
                            {
                                double x2 = (simp[v2][i] - simp[0][i]) / variations[i];
                                lengthSqr += x2 * x2;
                                innerProduct += x2 * simp[v][i];
                            }
                            if (lengthSqr > 0)
                            {
                                for (int i = 0; i < numParams; i++)
                                    simp[v][i] -= ((simp[v2][i] - simp[0][i]) / variations[i]) * (innerProduct / lengthSqr);
                            }
                        }
                    }
                    double sumSqr = 0;
                    for (int i = 0; i < numParams; i++)
                        sumSqr += simp[v][i] * simp[v][i];
                    if (sumSqr < 1e-14)
                        continue;
                    if (numTries > 2 && sumSqr > 1e-6)
                        sumSqr = 1.0;
                    for (int i = 0; i < numParams; i++)
                        simp[v][i] = simp[0][i] + simp[v][i] / Math.Sqrt(sumSqr) * variations[i];
                    evaluate(simp[v]);
                } while (double.IsNaN(value(simp[v])) && (status == SUCCESS || status == REINITIALIZATION_FAILURE));
            }
            return true;
        }

        private double[] makeNewParamVariations(double[][] simp, int bestVertexNumber, double[] initialParams, double[] initialParamVariations)
        {
            double[] paramVariations = new double[numParams];
            double[] relatedTo = new double[numParams];
            double logTypicalRelativeVariation = 0;
            for (int i = 0; i < numParams; i++)
            {
                for (int v = 0; v < numVertices; v++)
                {
                    if (v != bestVertexNumber)
                    {
                        double delta = Math.Abs(simp[v][i] - simp[bestVertexNumber][i]);
                        paramVariations[i] += delta * delta;
                    }
                }
                paramVariations[i] = 10.0 * Math.Sqrt(paramVariations[i]);
                relatedTo[i] = initialParamVariations != null && initialParamVariations.Length >= numParams
                    ? initialParamVariations[i]
                    : Math.Max(initialParams != null && i < initialParams.Length ? Math.Abs(initialParams[i]) : 0.0, Math.Abs(simp[bestVertexNumber][i]));
                double logRelativeVariation = (relatedTo[i] <= 0 || paramVariations[i] > relatedTo[i]) ? 0 :
                    Math.Log(Math.Max(1e-300, paramVariations[i] / relatedTo[i]));
                logTypicalRelativeVariation += logRelativeVariation;
            }
            logTypicalRelativeVariation /= numParams;
            double typicalRelativeVariation = Math.Exp(logTypicalRelativeVariation);
            const double WORST_RATIO = 1e-3;
            for (int i = 0; i < numParams; i++)
            {
                if (relatedTo[i] > 0 && paramVariations[i] < relatedTo[i] && paramVariations[i] / relatedTo[i] < typicalRelativeVariation * WORST_RATIO)
                    paramVariations[i] = relatedTo[i] * typicalRelativeVariation * WORST_RATIO;
                if (paramResolutions != null && i < paramResolutions.Length && paramVariations[i] < 10.0 * paramResolutions[i])
                    paramVariations[i] = 10.0 * paramResolutions[i];
            }
            return paramVariations;
        }

        private void evaluate(double[] vertex)
        {
            vertex[numParams] = userFunction.userFunction(vertex, 0);
        }

        private double value(double[] vertex) => vertex[numParams];

        private static void copyVertex(double[] newVertex, double[] vertex)
        {
            Array.Copy(newVertex, 0, vertex, 0, newVertex.Length);
        }

        private void order(double[][] simp, int[] worstNextBestArray)
        {
            int worst = 0, best = 0;
            for (int i = 0; i < numVertices; i++)
            {
                if (value(simp[i]) < value(simp[best])) best = i;
                if (value(simp[i]) > value(simp[worst])) worst = i;
            }
            int nextWorst = best;
            for (int i = 0; i < numVertices; i++)
            {
                if (i != worst && value(simp[i]) > value(simp[nextWorst]))
                    nextWorst = i;
            }
            worstNextBestArray[WORST] = worst;
            worstNextBestArray[NEXT_WORST] = nextWorst;
            worstNextBestArray[BEST] = best;
        }
    }
}
