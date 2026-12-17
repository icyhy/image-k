using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using ImageK.Gui;
using ImageK.Macros;
using ImageK.Util;

namespace ImageK.Measure
{
    /** Curve fitting class based on the Simplex method in the Minimizer class. */
    public class CurveFitter : UserFunction
    {
        /** Constants for the built-in fit functions */
        public const int STRAIGHT_LINE = 0, POLY2 = 1, POLY3 = 2, POLY4 = 3,
            EXPONENTIAL = 4, POWER = 5, LOG = 6, RODBARD = 7, GAMMA_VARIATE = 8, LOG2 = 9,
            RODBARD2 = 10, EXP_WITH_OFFSET = 11, GAUSSIAN = 12, EXP_RECOVERY = 13,
            INV_RODBARD = 14, EXP_REGRESSION = 15, POWER_REGRESSION = 16,
            POLY5 = 17, POLY6 = 18, POLY7 = 19, POLY8 = 20,
            GAUSSIAN_NOOFFSET = 21, EXP_RECOVERY_NOOFFSET = 22, CHAPMAN = 23, ERF = 24;

        /** Nicer sequence of the built-in function types */
        public static readonly int[] sortedTypes =
        {
            STRAIGHT_LINE, POLY2, POLY3, POLY4,
            POLY5, POLY6, POLY7, POLY8,
            POWER, POWER_REGRESSION,
            EXPONENTIAL, EXP_REGRESSION, EXP_WITH_OFFSET,
            EXP_RECOVERY, EXP_RECOVERY_NOOFFSET,
            LOG, LOG2,
            GAUSSIAN, GAUSSIAN_NOOFFSET, ERF,
            RODBARD, RODBARD2, INV_RODBARD,
            GAMMA_VARIATE, CHAPMAN
        };

        /** Names of the built-in fit functions */
        public static string[] fitList =
        {
            "Straight Line", "2nd Degree Polynomial",
            "3rd Degree Polynomial", "4th Degree Polynomial", "Exponential", "Power",
            "Log", "Rodbard", "Gamma Variate", "y = a+b*ln(x-c)", "Rodbard (NIH Image)",
            "Exponential with Offset", "Gaussian", "Exponential Recovery",
            "Inverse Rodbard", "Exponential (linear regression)", "Power (linear regression)",
            "5th Degree Polynomial", "6th Degree Polynomial", "7th Degree Polynomial", "8th Degree Polynomial",
            "Gaussian (no offset)", "Exponential Recovery (no offset)",
            "Chapman-Richards", "Error Function"
        };

        /** Equations of the built-in fit functions */
        public static string[] fList =
        {
            "y = a+bx", "y = a+bx+cx^2",
            "y = a+bx+cx^2+dx^3", "y = a+bx+cx^2+dx^3+ex^4",
            "y = a*exp(bx)", "y = a*x^b", "y = a*ln(bx)",
            "y = d+(a-d)/(1+(x/c)^b)", "y = b*(x-a)^c*exp(-(x-a)/d)",
            "y = a+b*ln(x-c)", "x = d+(a-d)/(1+(y/c)^b) [y = c*((x-a)/(d-x))^(1/b)]",
            "y = a*exp(-bx) + c", "y = a + (b-a)*exp(-(x-c)*(x-c)/(2*d*d))",
            "y = a*(1-exp(-b*x)) + c", "y = c*((x-a)/(d-x))^(1/b)",
            "y = a*exp(bx)", "y = a*x^b",
            "y = a+bx+cx^2+dx^3+ex^4+fx^5", "y = a+bx+cx^2+dx^3+ex^4+fx^5+gx^6",
            "y = a+bx+cx^2+dx^3+ex^4+fx^5+gx^6+hx^7", "y = a+bx+cx^2+dx^3+ex^4+fx^5+gx^6+hx^7+ix^8",
            "y = a*exp(-(x-b)*(x-b)/(2*c*c))",
            "y = a*(1-exp(-b*x))",
            "y = a*(1-exp(-b*x))^c",
            "y = a+b*erf((x-c)/d)"
        };

        /** ImageJ Macro language code for the built-in functions */
        public static string[] fMacro =
        {
            "y = a+x*b", "y = a+x*(b+x*c)",
            "y = a+x*(b+x*(c+x*d))", "y = a+x*(b+x*(c+x*(d+x*e)))",
            "y = a*Math.exp(b*x)", "y = a*Math.pow(x,b)", "y = a*Math.log(b*x)",
            "y = d+(a-d)/(1+Math.pow(x/c,b))", "y = b*Math.pow(x-a,c)*Math.exp(-(x-a)/d)",
            "y = a+b*Math.log(x-c)", "y = c*Math.pow((x-a)/(d-x),1/b)",
            "y = a*Math.exp(-b*x)+c", "y = a+(b-a)*Math.exp(-(x-c)*(x-c)/(2*d*d))",
            "y = a*(1-Math.exp(-b*x))+c", "y = c*Math.pow((x-a)/(d-x),1/b)",
            "y = a*Math.exp(b*x)", "y = a*Math.pow(x,b)",
            "y = a+x*(b+x*(c+x*(d+x*(e+x*f))))", "y = a+x*(b+x*(c+x*(d+x*(e+x*(f+x*g)))))",
            "y = a+x*(b+x*(c+x*(d+x*(e+x*(f+x*(g+x*h))))))", "y = a+x*(b+x*(c+x*(d+x*(e+x*(f+x*(g+x*(h+x*i)))))))",
            "y = a*Math.exp(-(x-b)*(x-b)/(2*c*c))",
            "y = a*(1-Math.exp(-b*x))",
            "y = a*Math.pow(1-Math.exp(-b*x),c)",
            "y = a+b*Math.erf((x-c)/d)"
        };

        public const int IterFactor = 500;
        private const int CUSTOM = 100;
        private const int GAUSSIAN_INTERNAL = 101;
        private const int RODBARD_INTERNAL = 102;

        private int fitType = -1;
        private double[] xData, yData;
        private double[] weights;
        private double[] xDataSave, yDataSave;
        private int numPoints;
        private double ySign = 0;
        private double sumY = double.NaN, sumY2 = double.NaN;
        private double sumWeights = double.NaN;
        private int numParams;
        private double[] initialParams;
        private double[] initialParamVariations;
        private double[] minimizerInitialParams;
        private double[] minimizerInitialParamVariations;
        private double maxRelError = 1e-10;
        private long time;
        private int customParamCount;
        private string customFormula;
        private Interpreter macro;
        private int macroStartProgramCounter;
        private UserFunction userFunctionImpl;
        private int numRegressionParams;
        private int offsetParam = -1;
        private int factorParam = -1;
        private bool hasSlopeParam;
        private double[] finalParams;
        private bool linearRegressionUsed;
        private bool restrictPower;
        private readonly Minimizer minimizer = new Minimizer();
        private int minimizerStatus = Minimizer.INITIALIZATION_FAILURE;
        private string errorString;
        private static string[] sortedFitList;
        private static Dictionary<string, int> namesTable;

        /** Construct a new CurveFitter. */
        public CurveFitter(double[] xData, double[] yData)
        {
            int cleanPoints = 0;
            for (int jj = 0; jj < xData.Length; jj++)
            {
                if (!double.IsNaN(xData[jj] + yData[jj]))
                    cleanPoints++;
            }
            if (cleanPoints == xData.Length)
            {
                this.xData = xData;
                this.yData = yData;
            }
            else
            {
                double[] cleanX = new double[cleanPoints];
                double[] cleanY = new double[cleanPoints];
                int ptr = 0;
                for (int jj = 0; jj < xData.Length; jj++)
                {
                    if (!double.IsNaN(xData[jj] + yData[jj]))
                    {
                        cleanX[ptr] = xData[jj];
                        cleanY[ptr] = yData[jj];
                        ptr++;
                    }
                }
                this.xData = cleanX;
                this.yData = cleanY;
            }
            numPoints = this.xData.Length;
        }

        public void doFit(int fitType)
        {
            doFit(fitType, false);
        }

        public void doFit(int fitType, bool showSettings)
        {
            if (!((fitType >= STRAIGHT_LINE && fitType < fitList.Length) || fitType == CUSTOM))
                throw new ArgumentException("Invalid fit type");
            if (fitType == CUSTOM && macro == null && userFunctionImpl == null)
                throw new ArgumentException("No custom formula!");
            this.fitType = fitType;
            linearRegressionUsed = false;
            errorString = null;
            if (isModifiedFitType(fitType))
            {
                if (!prepareModifiedFitType(fitType))
                    return;
            }
            numParams = getNumParams();
            if (fitType != CUSTOM)
                getOffsetAndFactorParams();
            calculateSumYandY2();
            long startTime = Environment.TickCount64;
            if (this.fitType == STRAIGHT_LINE)
            {
                finalParams = new double[] { 0, 0, 0 };
                doRegression(finalParams);
                linearRegressionUsed = true;
            }
            else
            {
                minimizer.setFunction(this, numParams - numRegressionParams);
                minimizer.setExtraArrayElements(numRegressionParams);
                if (macro != null)
                    minimizer.setMaximumThreads(1);
                if (!makeInitialParamsAndVariations(fitType))
                    return;
                if (showSettings)
                    settingsDialog();
                if (numRegressionParams > 0)
                    modifyInitialParamsAndVariations();
                else
                {
                    minimizerInitialParams = initialParams;
                    minimizerInitialParamVariations = initialParamVariations;
                }
                startTime = Environment.TickCount64;
                double maxAbsError = Math.Min(1e-6, maxRelError) * Math.Sqrt(sumY2);
                minimizer.setMaxError(maxRelError, maxAbsError);
                minimizerStatus = minimizer.minimize(minimizerInitialParams, minimizerInitialParamVariations);
                finalParams = minimizer.getParams();
                if (numRegressionParams > 0)
                    minimizerParamsToFullParams(finalParams, false);
            }
            if (isModifiedFitType(fitType))
                postProcessModifiedFitType(fitType);
            if (fitType == ERF && finalParams[3] < 0)
            {
                finalParams[1] = -finalParams[1];
                finalParams[3] = -finalParams[3];
            }
            switch (fitType)
            {
                case GAUSSIAN:
                    finalParams[3] = Math.Abs(finalParams[3]);
                    break;
                case GAUSSIAN_NOOFFSET:
                    finalParams[2] = Math.Abs(finalParams[2]);
                    break;
            }
            time = Environment.TickCount64 - startTime;
        }

        public int doCustomFit(string equation, double[] initialParams, bool showSettings)
        {
            customFormula = null;
            userFunctionImpl = null;
            macro = null;
            customParamCount = getNumParams(equation);
            if (customParamCount == 0)
                return 0;
            customFormula = equation;
            string code =
                "var x, a, b, c, d, e, f;\n" +
                "function dummy() {}\n" +
                equation + ";\n";
            macroStartProgramCounter = 21;
            bool prevBatch = Interpreter.isBatchMode();
            macro = new Interpreter();
            try
            {
                macro.run(code, null);
            }
            catch (Exception e)
            {
                if (!string.Equals(Macro.MACRO_CANCELED, e.Message, StringComparison.Ordinal))
                    IJ.handleException(e);
            }
            finally
            {
                if (!prevBatch)
                    Interpreter.setBatchMode(false);
            }
            if (macro.wasError)
            {
                macro = null;
                return 0;
            }
            this.initialParams = initialParams;
            doFit(CUSTOM, showSettings);
            return customParamCount;
        }

        public void doCustomFit(UserFunction userFunction, int numParams, string formula,
            double[] initialParams, double[] initialParamVariations, bool showSettings)
        {
            macro = null;
            userFunctionImpl = userFunction;
            customParamCount = numParams;
            this.initialParams = initialParams;
            this.initialParamVariations = initialParamVariations;
            customFormula = formula ?? "(defined in plugin)";
            doFit(CUSTOM, showSettings);
        }

        public void setInitialParameters(double[] initialParams) => this.initialParams = initialParams;

        public void setWeights(double[] weights) => this.weights = weights;

        public Minimizer getMinimizer() => minimizer;

        public void setOffsetMultiplySlopeParams(int offsetParam, int multiplyParam, int slopeParam)
        {
            if (multiplyParam >= 0 && slopeParam >= 0)
                throw new ArgumentException("CurveFitter: only one of multiplyParam and slopeParam may be given (i.e., >=0)");
            this.offsetParam = offsetParam;
            hasSlopeParam = slopeParam >= 0;
            factorParam = hasSlopeParam ? slopeParam : multiplyParam;
            numRegressionParams = 0;
            if (factorParam >= 0 && factorParam == offsetParam)
                throw new ArgumentException("CurveFitter: offsetParam and slopeParam/factorParam must be different");
            if (offsetParam >= 0) numRegressionParams++;
            if (factorParam >= 0) numRegressionParams++;
        }

        public int getNumParams()
        {
            return fitType == CUSTOM ? customParamCount : getNumParams(fitType);
        }

        public static int getNumParams(int fitType)
        {
            switch (fitType)
            {
                case STRAIGHT_LINE: return 2;
                case POLY2: return 3;
                case POLY3: return 4;
                case POLY4: return 5;
                case POLY5: return 6;
                case POLY6: return 7;
                case POLY7: return 8;
                case POLY8: return 9;
                case EXPONENTIAL: case EXP_REGRESSION: return 2;
                case POWER: case POWER_REGRESSION: return 2;
                case EXP_RECOVERY_NOOFFSET: return 2;
                case LOG: return 2;
                case LOG2: return 3;
                case GAUSSIAN_NOOFFSET: return 3;
                case EXP_RECOVERY: return 3;
                case CHAPMAN: return 3;
                case EXP_WITH_OFFSET: return 3;
                case RODBARD: case RODBARD2: case INV_RODBARD: case RODBARD_INTERNAL: return 4;
                case GAMMA_VARIATE: return 4;
                case GAUSSIAN: case GAUSSIAN_INTERNAL: return 4;
                case ERF: return 4;
                default: return 0;
            }
        }

        public static int getNumParams(string customFormula)
        {
            if (string.IsNullOrEmpty(customFormula))
                return 0;
            Macros.Program pgm = new Tokenizer().tokenize(customFormula);
            if (!pgm.hasWord("y") || !pgm.hasWord("x"))
                return 0;
            string[] pars = { "a", "b", "c", "d", "e", "f" };
            int count = 0;
            for (int i = 0; i < pars.Length; i++)
            {
                if (pgm.hasWord(pars[i]))
                    count++;
            }
            return count;
        }

        public double f(double x)
        {
            if (finalParams == null)
                finalParams = minimizer.getParams();
            return f(finalParams, x);
        }

        public double f(double[] p, double x)
        {
            if (fitType != CUSTOM)
                return f(fitType, p, x);
            if (macro == null)
                return userFunctionImpl.userFunction(p, x);
            macro.setVariable("x", x);
            macro.setVariable("a", p[0]);
            if (customParamCount > 1) macro.setVariable("b", p[1]);
            if (customParamCount > 2) macro.setVariable("c", p[2]);
            if (customParamCount > 3) macro.setVariable("d", p[3]);
            if (customParamCount > 4) macro.setVariable("e", p[4]);
            if (customParamCount > 5) macro.setVariable("f", p[5]);
            macro.run(macroStartProgramCounter);
            return macro.getVariable("y");
        }

        /** Returns value of built-in 'fitType' formula value for parameters "p" at "x" */
        public static double f(int fitType, double[] p, double x)
        {
            switch (fitType)
            {
                case STRAIGHT_LINE:
                    return p[0] + x * p[1];
                case POLY2:
                    return p[0] + x * (p[1] + x * p[2]);
                case POLY3:
                    return p[0] + x * (p[1] + x * (p[2] + x * p[3]));
                case POLY4:
                    return p[0] + x * (p[1] + x * (p[2] + x * (p[3] + x * p[4])));
                case POLY5:
                    return p[0] + x * (p[1] + x * (p[2] + x * (p[3] + x * (p[4] + x * p[5]))));
                case POLY6:
                    return p[0] + x * (p[1] + x * (p[2] + x * (p[3] + x * (p[4] + x * (p[5] + x * p[6])))));
                case POLY7:
                    return p[0] + x * (p[1] + x * (p[2] + x * (p[3] + x * (p[4] + x * (p[5] + x * (p[6] + x * p[7]))))));
                case POLY8:
                    return p[0] + x * (p[1] + x * (p[2] + x * (p[3] + x * (p[4] + x * (p[5] + x * (p[6] + x * (p[7] + x * p[8])))))));
                case EXPONENTIAL:
                case EXP_REGRESSION:
                    return p[0] * Math.Exp(p[1] * x);
                case EXP_WITH_OFFSET:
                    return p[0] * Math.Exp(-p[1] * x) + p[2];
                case EXP_RECOVERY:
                    return p[0] * (1.0 - Math.Exp(-p[1] * x)) + p[2];
                case EXP_RECOVERY_NOOFFSET:
                    return p[0] * (1.0 - Math.Exp(-p[1] * x));
                case CHAPMAN:
                    return p[0] * Math.Pow(1.0 - Math.Exp(-p[1] * x), p[2]);
                case GAUSSIAN:
                    return p[0] + (p[1] - p[0]) * Math.Exp(-(x - p[2]) * (x - p[2]) / (2.0 * p[3] * p[3]));
                case GAUSSIAN_INTERNAL:
                    return p[0] + p[1] * Math.Exp(-(x - p[2]) * (x - p[2]) / (2.0 * p[3] * p[3]));
                case GAUSSIAN_NOOFFSET:
                    return p[0] * Math.Exp(-(x - p[1]) * (x - p[1]) / (2.0 * p[2] * p[2]));
                case POWER:
                case POWER_REGRESSION:
                    return p[0] * Math.Pow(x, p[1]);
                case LOG:
                    if (x == 0.0)
                        return -1000.0 * p[0];
                    return p[0] * Math.Log(p[1] * x);
                case RODBARD:
                {
                    double ex = Math.Pow(x / p[2], p[1]);
                    return p[3] + (p[0] - p[3]) / (1.0 + ex);
                }
                case RODBARD_INTERNAL:
                {
                    double ex = Math.Pow(x / p[2], p[1]);
                    return p[3] + p[0] / (1.0 + ex);
                }
                case GAMMA_VARIATE:
                {
                    if (p[0] >= x) return 0.0;
                    if (p[1] <= 0 || p[2] <= 0 || p[3] <= 0) return double.NaN;
                    double pw = Math.Pow(x - p[0], p[2]);
                    double e = Math.Exp(-(x - p[0]) / p[3]);
                    return p[1] * pw * e;
                }
                case LOG2:
                {
                    double tmp = x - p[2];
                    if (tmp <= 0)
                        return double.NaN;
                    return p[0] + p[1] * Math.Log(tmp);
                }
                case INV_RODBARD:
                case RODBARD2:
                {
                    double y;
                    if (p[3] - x < 2.0 * double.Epsilon || x < p[0])
                        y = fitType == INV_RODBARD ? double.NaN : 0.0;
                    else
                    {
                        y = (x - p[0]) / (p[3] - x);
                        y = Math.Pow(y, 1.0 / p[1]);
                        y = y * p[2];
                    }
                    return y;
                }
                case ERF:
                    return p[0] + p[1] * IJMath.erf((x - p[2]) / p[3]);
                default:
                    return 0.0;
            }
        }

        public double[] getParams()
        {
            return finalParams ?? minimizer.getParams();
        }

        public double[] getResiduals()
        {
            double[] pars = getParams();
            double[] residuals = new double[xData.Length];
            for (int i = 0; i < xData.Length; i++)
                residuals[i] = yData[i] - f(pars, xData[i]);
            return residuals;
        }

        public double getSumResidualsSqr() => getParams()[numParams];

        public double getSD()
        {
            double[] residuals = getResiduals();
            int n = residuals.Length;
            double sum = 0.0, sum2 = 0.0;
            for (int i = 0; i < n; i++)
            {
                sum += residuals[i];
                sum2 += residuals[i] * residuals[i];
            }
            double stdDev = sum2 - sum * sum / n;
            return Math.Sqrt(stdDev / (n - 1.0));
        }

        public double getRSquared()
        {
            if (double.IsNaN(sumY))
                calculateSumYandY2();
            double sumMeanDiffSqr = sumY2 - sumY * sumY / sumWeights;
            double rSquared = 0.0;
            if (sumMeanDiffSqr > 0.0)
                rSquared = 1.0 - getSumResidualsSqr() / sumMeanDiffSqr;
            return rSquared;
        }

        public double getFitGoodness()
        {
            if (double.IsNaN(sumY))
                calculateSumYandY2();
            double sumMeanDiffSqr = sumY2 - sumY * sumY / sumWeights;
            double fitGoodness = 0.0;
            int degreesOfFreedom = numPoints - getNumParams();
            if (sumMeanDiffSqr > 0.0 && degreesOfFreedom > 0)
                fitGoodness = 1.0 - (getSumResidualsSqr() / sumMeanDiffSqr) * numPoints / degreesOfFreedom;
            return fitGoodness;
        }

        public int getStatus() => linearRegressionUsed ? Minimizer.SUCCESS : minimizerStatus;

        public string getStatusString() => errorString ?? Minimizer.STATUS_STRING[getStatus()];

        public string getResultString()
        {
            string resultS = "\nFormula: " + getFormula()
                + "\nMacro code: " + getMacroCode()
                + "\nStatus: " + getStatusString();
            if (getStatus() == Minimizer.INITIALIZATION_FAILURE)
                return resultS;
            if (!linearRegressionUsed)
                resultS += "\nNumber of completed minimizations: " + minimizer.getCompletedMinimizations();
            resultS += "\nNumber of iterations: " + getIterations();
            if (!linearRegressionUsed)
                resultS += " (max: " + minimizer.getMaxIterations() + ")";
            resultS += "\nTime: " + time + " ms"
                + "\nSum of residuals squared: " + IJ.d2s(getSumResidualsSqr(), 5, 9)
                + "\nStandard deviation: " + IJ.d2s(getSD(), 5, 9)
                + "\nR^2: " + IJ.d2s(getRSquared(), 5)
                + "\nParameters:";
            char pChar = 'a';
            double[] pVal = getParams();
            for (int i = 0; i < numParams; i++)
            {
                resultS += "\n\t" + pChar + " = " + IJ.d2s(pVal[i], 5, 9);
                pChar++;
            }
            return resultS;
        }

        public void setRestarts(int maxRestarts) => minimizer.setMaxRestarts(maxRestarts);

        public void setMaxError(double maxRelError)
        {
            if (double.IsNaN(maxRelError)) return;
            if (maxRelError > 0.1) maxRelError = 0.1;
            if (maxRelError < 1e-16) maxRelError = 1e-16;
            this.maxRelError = maxRelError;
        }

        public void setStatusAndEsc(string ijStatusString, bool checkEscape) => minimizer.setStatusAndEsc(ijStatusString, checkEscape);

        public int getIterations() => linearRegressionUsed ? 1 : minimizer.getIterations();

        public int getMaxIterations() => minimizer.getMaxIterations();

        public void setMaxIterations(int maxIter) => minimizer.setMaxIterations(maxIter);

        public int getRestarts() => minimizer.getMaxRestarts();

        public double[] getXPoints() => xData;

        public double[] getYPoints() => yData;

        public int getFit() => fitType;

        public string getName()
        {
            if (fitType == CUSTOM)
                return "User-defined";
            if (fitType == GAUSSIAN_INTERNAL)
                fitType = GAUSSIAN;
            else if (fitType == RODBARD_INTERNAL)
                fitType = RODBARD;
            return fitList[fitType];
        }

        public string getFormula()
        {
            if (fitType == CUSTOM)
                return customFormula;
            if (fitType == GAUSSIAN_INTERNAL)
                fitType = GAUSSIAN;
            else if (fitType == RODBARD_INTERNAL)
                fitType = RODBARD;
            return fList[fitType];
        }

        public string getMacroCode()
        {
            if (fitType == CUSTOM)
                return customFormula;
            if (fitType == GAUSSIAN_INTERNAL)
                fitType = GAUSSIAN;
            else if (fitType == RODBARD_INTERNAL)
                fitType = RODBARD;
            return fMacro[fitType];
        }

        public static string[] getSortedFitList()
        {
            if (sortedFitList == null)
            {
                string[] tmpList = new string[fitList.Length];
                for (int i = 0; i < fitList.Length; i++)
                    tmpList[i] = fitList[sortedTypes[i]];
                sortedFitList = tmpList;
            }
            return sortedFitList;
        }

        public static int getFitCode(string fitName)
        {
            if (namesTable == null)
            {
                Dictionary<string, int> h = new Dictionary<string, int>();
                for (int i = 0; i < fitList.Length; i++)
                    h[fitList[i]] = i;
                namesTable = h;
            }
            return fitName != null && namesTable.TryGetValue(fitName, out int idx) ? idx : -1;
        }

        public double userFunction(double[] pars, double dummy)
        {
            double sumResidualsSqr = 0.0;
            if (numRegressionParams == 0)
            {
                for (int i = 0; i < numPoints; i++)
                {
                    double fValue = f(pars, xData[i]);
                    double resSqr = sqr(fValue - yData[i]);
                    if (weights != null) resSqr *= weights[i];
                    sumResidualsSqr += resSqr;
                }
            }
            else
            {
                minimizerParamsToFullParams(pars, true);
                doRegression(pars);
                sumResidualsSqr = fullParamsToMinimizerParams(pars);
            }
            return sumResidualsSqr;
        }

        private void minimizerParamsToFullParams(double[] pars, bool forRegression)
        {
            double offset = 0;
            double factor = hasSlopeParam ? 0 : 1;
            double sumResidualsSqr = 0;
            if (!forRegression)
            {
                int i = pars.Length - 1;
                if (factorParam >= 0)
                    factor = pars[i--];
                if (offsetParam >= 0)
                    offset = pars[i];
                sumResidualsSqr = pars[numParams - numRegressionParams];
                pars[numParams] = sumResidualsSqr;
            }
            for (int i = numParams - 1, iM = numParams - numRegressionParams - 1; i >= 0; i--)
            {
                if (i == offsetParam)
                    pars[i] = offset;
                else if (i == factorParam)
                    pars[i] = factor;
                else if (iM >= 0)
                    pars[i] = pars[iM--];
                else
                    pars[i] = double.NaN;
            }
            pars[numParams] = sumResidualsSqr;
        }

        private void doRegression(double[] pars)
        {
            double sumX = 0, sumX2 = 0, sumXY = 0;
            double localSumY = 0, localSumY2 = 0;
            double localSumWeights = 0;
            for (int i = 0; i < numPoints; i++)
            {
                double fValue = fitType == STRAIGHT_LINE ? 0 : f(pars, xData[i]);
                if (double.IsNaN(fValue))
                {
                    pars[numParams] = double.NaN;
                    return;
                }
                double w = weights == null ? 1.0 : weights[i];
                localSumWeights += w;
                if (hasSlopeParam)
                {
                    double x = xData[i];
                    double y = yData[i] - fValue;
                    sumX += x * w;
                    sumX2 += x * x * w;
                    sumXY += x * y * w;
                    localSumY2 += y * y * w;
                    localSumY += y * w;
                }
                else
                {
                    sumX += fValue * w;
                    sumX2 += fValue * fValue * w;
                    sumXY += fValue * yData[i] * w;
                }
            }
            if (!hasSlopeParam)
            {
                localSumY = sumY;
                localSumY2 = sumY2;
            }
            double factor = 0;
            double sumResidualsSqr;
            if (offsetParam < 0)
            {
                factor = sumXY / sumX2;
                if (double.IsNaN(factor) || double.IsInfinity(factor))
                    factor = 0;
                sumResidualsSqr = localSumY2 + factor * (factor * sumX2 - 2.0 * sumXY);
                if (sumResidualsSqr < 2e-15 * localSumY2)
                    sumResidualsSqr = 2e-15 * localSumY2;
            }
            else
            {
                if (factorParam >= 0)
                {
                    factor = (sumXY - sumX * localSumY / localSumWeights) / (sumX2 - sumX * sumX / localSumWeights);
                    if (restrictPower && factor <= 0)
                        factor = 1e-100;
                    else if (double.IsNaN(factor) || double.IsInfinity(factor))
                        factor = 0;
                }
                double offset = (localSumY - factor * sumX) / localSumWeights;
                pars[offsetParam] = offset;
                sumResidualsSqr = sqr(factor) * sumX2 + localSumWeights * sqr(offset) + localSumY2 +
                    2.0 * factor * offset * sumX - 2.0 * factor * sumXY - 2.0 * offset * localSumY;
                double minFloor = 2e-15 * (sqr(factor) * sumX2 + localSumWeights * sqr(offset) + localSumY2);
                if (sumResidualsSqr < minFloor)
                    sumResidualsSqr = minFloor;
            }
            pars[numParams] = sumResidualsSqr;
            if (factorParam >= 0)
                pars[factorParam] = factor;
        }

        private double fullParamsToMinimizerParams(double[] pars)
        {
            double offset = offsetParam >= 0 ? pars[offsetParam] : 0;
            double factor = factorParam >= 0 ? pars[factorParam] : 0;
            double sumResidualsSqr = pars[numParams];

            for (int k = 0, iNew = 0; k < numParams; k++)
            {
                if (k != factorParam && k != offsetParam)
                    pars[iNew++] = pars[k];
            }
            int i = pars.Length - 1;
            if (factorParam >= 0)
                pars[i--] = factor;
            if (offsetParam >= 0)
                pars[i--] = offset;
            pars[i] = sumResidualsSqr;
            return sumResidualsSqr;
        }

        private void modifyInitialParamsAndVariations()
        {
            minimizerInitialParams = (double[])initialParams.Clone();
            minimizerInitialParamVariations = (double[])initialParamVariations.Clone();
            if (numRegressionParams > 0)
            {
                for (int i = 0, iNew = 0; i < numParams; i++)
                {
                    if (i != factorParam && i != offsetParam)
                    {
                        minimizerInitialParams[iNew] = minimizerInitialParams[i];
                        minimizerInitialParamVariations[iNew] = minimizerInitialParamVariations[i];
                        iNew++;
                    }
                }
            }
        }

        private static double signum(double v) => double.IsNaN(v) ? double.NaN : Math.Sign(v);

        private bool makeInitialParamsAndVariations(int origFitType)
        {
            if (numPoints == 0)
            {
                errorString = "No data to fit";
                return false;
            }
            bool hasInitialParams = initialParams != null;
            bool hasInitialParamVariations = initialParamVariations != null;
            if (!hasInitialParams)
            {
                initialParams = new double[numParams];
                if (origFitType == CUSTOM)
                {
                    for (int i = 0; i < numParams; i++)
                        initialParams[i] = 1.0;
                }
            }
            if (!hasInitialParamVariations)
                initialParamVariations = new double[numParams];
            if (origFitType == CUSTOM)
            {
                if (!hasInitialParamVariations)
                {
                    for (int i = 0; i < numParams; i++)
                    {
                        initialParamVariations[i] = 0.1 * initialParams[i];
                        if (initialParamVariations[i] == 0)
                            initialParamVariations[i] = 0.01;
                    }
                }
                return true;
            }

            double firstx = xData[0];
            double firsty = yData[0];
            double lastx = xData[numPoints - 1];
            double lasty = yData[numPoints - 1];
            double xMin = firstx, xMax = firstx;
            double yMin = firsty, yMax = firsty;
            double xMean = firstx, yMean = firsty;
            double xOfMax = firstx;
            for (int i = 1; i < numPoints; i++)
            {
                xMean += xData[i];
                yMean += yData[i];
                if (xData[i] > xMax) xMax = xData[i];
                if (xData[i] < xMin) xMin = xData[i];
                if (yData[i] > yMax) { yMax = yData[i]; xOfMax = xData[i]; }
                if (yData[i] < yMin) yMin = yData[i];
            }
            xMean /= numPoints;
            yMean /= numPoints;

            double slope = (lasty - firsty) / (lastx - firstx);
            if (double.IsNaN(slope) || double.IsInfinity(slope)) slope = 0;

            if (xMin < 0 && (origFitType == POWER || origFitType == CHAPMAN))
            {
                errorString = "Cannot fit " + fitList[origFitType] + " when x<0";
                return false;
            }
            if (xMin < 0 && xMax > 0 && origFitType == RODBARD)
            {
                errorString = "Cannot fit " + fitList[origFitType] + " to mixture of x<0 and x>0";
                return false;
            }
            if (xMin <= 0 && origFitType == LOG)
            {
                errorString = "Cannot fit " + fitList[origFitType] + " when x<=0";
                return false;
            }

            if (!hasInitialParams)
            {
                switch (origFitType)
                {
                    case EXPONENTIAL:
                        initialParams[1] = 1.0 / (xMax - xMin + 1e-100) * signum(yMean) * signum(slope);
                        initialParams[0] = yMean / Math.Exp(initialParams[1] * xMean);
                        break;
                    case EXP_WITH_OFFSET:
                    case EXP_RECOVERY:
                        initialParams[1] = 1.0 / (xMax - xMin + 1e-100);
                        initialParams[0] = (yMax - yMin + 1e-100) / Math.Exp(initialParams[1] * xMean) * signum(slope) *
                            (origFitType == EXP_RECOVERY ? 1.0 : -1.0);
                        initialParams[2] = 0.5 * yMean;
                        break;
                    case EXP_RECOVERY_NOOFFSET:
                        initialParams[1] = 1.0 / (xMax - xMin + 1e-100) * signum(yMean) * signum(slope);
                        initialParams[0] = yMean / Math.Exp(initialParams[1] * xMean);
                        break;
                    case POWER:
                        initialParams[0] = yMean / Math.Abs(xMean + 1e-100);
                        initialParams[1] = 1.0;
                        break;
                    case LOG:
                        initialParams[0] = yMean;
                        initialParams[1] = Math.E / (xMax + 1e-100);
                        break;
                    case LOG2:
                        initialParams[0] = yMean;
                        initialParams[1] = (yMax - yMin + 1e-100) / (xMax - xMin + 1e-100);
                        initialParams[2] = Math.Min(0.0, -xMin - 0.1 * (xMax - xMin) - 1e-100);
                        break;
                    case RODBARD:
                        initialParams[0] = firsty;
                        initialParams[1] = 1.0;
                        initialParams[2] = xMin < 0 ? xMin : xMax;
                        initialParams[3] = lasty;
                        break;
                    case INV_RODBARD:
                    case RODBARD2:
                        initialParams[0] = xMin - 0.1 * (xMax - xMin);
                        initialParams[1] = slope >= 0 ? 1.0 : -1.0;
                        initialParams[2] = yMax;
                        initialParams[3] = xMax + (xMax - xMin);
                        break;
                    case GAMMA_VARIATE:
                    {
                        initialParams[0] = xMin;
                        double cd = xOfMax - xMin;
                        if (cd < 0.1 * (xMax - xMin)) cd = 0.1 * (xMax - xMin);
                        initialParams[2] = Math.Sqrt(cd);
                        initialParams[3] = Math.Sqrt(cd);
                        initialParams[1] = yMax / (Math.Pow(cd, initialParams[2]) * Math.Exp(-cd / initialParams[3]));
                        break;
                    }
                    case GAUSSIAN:
                        initialParams[0] = yMin;
                        initialParams[1] = yMax;
                        initialParams[2] = xOfMax;
                        initialParams[3] = 0.39894 * (xMax - xMin) * (yMean - yMin) / (yMax - yMin + 1e-100);
                        break;
                    case GAUSSIAN_NOOFFSET:
                        initialParams[0] = yMax;
                        initialParams[1] = xOfMax;
                        initialParams[2] = 0.39894 * (xMax - xMin) * yMean / (yMax + 1e-100);
                        break;
                    case CHAPMAN:
                        initialParams[0] = yMax;
                        initialParams[2] = 1.5;
                        for (int i = 1; i < numPoints; i++)
                        {
                            if (yData[i] > 0.5 * yMax && xData[i] != 0)
                            {
                                initialParams[1] = 1.0 / xData[i];
                                break;
                            }
                        }
                        if (double.IsNaN(initialParams[1]) || initialParams[1] <= 0 || initialParams[1] > 1000.0 / (xMax + 1e-100))
                            initialParams[1] = 10.0 / (xMax + 1e-100);
                        break;
                    case ERF:
                        initialParams[0] = 0.5 * (yMax + yMin);
                        initialParams[1] = 0.5 * (yMax - yMin + 1e-100) * (lasty > firsty ? 1.0 : -1.0);
                        initialParams[2] = xMin + (xMax - xMin) * (lasty > firsty ? yMax - yMean : yMean - yMin) / (yMax - yMin + 1e-100);
                        initialParams[3] = 0.1 * (xMax - xMin + 1e-100);
                        break;
                }
            }
            if (!hasInitialParamVariations)
            {
                for (int i = 0; i < numParams; i++)
                    initialParamVariations[i] = 0.1 * initialParams[i];
                switch (origFitType)
                {
                    case POLY2: case POLY3: case POLY4: case POLY5: case POLY6: case POLY7: case POLY8:
                    {
                        double xFactor = 0.5 * Math.Max(Math.Abs(xMax + xMin), xMax - xMin);
                        initialParamVariations[numParams - 1] = (yMax - yMin) / (Math.Pow(0.5 * (xMax - xMin), numParams - 1) + 1e-100);
                        for (int i = numParams - 2; i >= 0; i--)
                            initialParamVariations[i] = initialParamVariations[i + 1] * xFactor;
                        break;
                    }
                    case EXPONENTIAL:
                    case EXP_WITH_OFFSET:
                    case EXP_RECOVERY:
                        initialParamVariations[1] = 0.1 / (xMax - xMin + 1e-100);
                        break;
                    case RODBARD:
                        initialParamVariations[2] = 0.5 * Math.Max(xMax - xMin, Math.Abs(xMean));
                        initialParamVariations[3] = 0.5 * Math.Max(yMax - yMin, Math.Abs(yMax));
                        break;
                    case INV_RODBARD:
                        initialParamVariations[0] = 0.01 * Math.Max(xMax - xMin, Math.Abs(xMax));
                        initialParamVariations[2] = 0.1 * Math.Max(yMax - yMin, Math.Abs(yMax));
                        initialParamVariations[3] = 0.1 * Math.Max(xMax - xMin, Math.Abs(xMean));
                        break;
                    case GAMMA_VARIATE:
                    {
                        initialParamVariations[0] = 0.1 * Math.Max(yMax - yMin, Math.Abs(yMax));
                        double ab = xOfMax - firstx + 0.1 * (xMax - xMin + 1e-100);
                        initialParamVariations[2] = 0.1 * Math.Sqrt(ab);
                        initialParamVariations[3] = 0.1 * Math.Sqrt(ab);
                        break;
                    }
                    case GAUSSIAN:
                        initialParamVariations[2] = 0.2 * initialParams[3];
                        break;
                    case GAUSSIAN_NOOFFSET:
                        initialParamVariations[1] = 0.2 * initialParams[2];
                        break;
                    case ERF:
                        initialParamVariations[2] = 0.1 * (xMax - xMin + 1e-100);
                        initialParamVariations[3] = 0.5 * initialParams[3];
                        break;
                }
            }
            return true;
        }

        private void getOffsetAndFactorParams()
        {
            offsetParam = -1;
            factorParam = -1;
            hasSlopeParam = false;
            switch (fitType)
            {
                case STRAIGHT_LINE:
                case POLY2: case POLY3: case POLY4: case POLY5: case POLY6: case POLY7: case POLY8:
                    offsetParam = 0;
                    factorParam = 1;
                    hasSlopeParam = true;
                    break;
                case EXPONENTIAL:
                case EXP_RECOVERY_NOOFFSET:
                case CHAPMAN:
                case POWER:
                case LOG:
                case GAUSSIAN_NOOFFSET:
                    factorParam = 0;
                    break;
                case EXP_WITH_OFFSET:
                case EXP_RECOVERY:
                    offsetParam = 2;
                    factorParam = 0;
                    break;
                case LOG2:
                case GAUSSIAN_INTERNAL:
                case ERF:
                    offsetParam = 0;
                    factorParam = 1;
                    break;
                case RODBARD_INTERNAL:
                    offsetParam = 3;
                    factorParam = 0;
                    break;
                case INV_RODBARD:
                    factorParam = 2;
                    break;
                case GAMMA_VARIATE:
                    factorParam = 1;
                    break;
            }
            numRegressionParams = 0;
            if (offsetParam >= 0) numRegressionParams++;
            if (factorParam >= 0) numRegressionParams++;
        }

        private void calculateSumYandY2()
        {
            sumY = 0.0;
            sumY2 = 0.0;
            sumWeights = 0.0;
            double w = 1.0;
            for (int i = 0; i < numPoints; i++)
            {
                double y = yData[i];
                if (weights != null) w = weights[i];
                sumY += y * w;
                sumY2 += y * y * w;
                sumWeights += w;
            }
        }

        private static bool isModifiedFitType(int fitType)
        {
            return fitType == POWER_REGRESSION || fitType == EXP_REGRESSION || fitType == RODBARD ||
                   fitType == RODBARD2 || fitType == GAUSSIAN;
        }

        private bool prepareModifiedFitType(int origFitType)
        {
            if (origFitType == GAUSSIAN)
            {
                fitType = GAUSSIAN_INTERNAL;
                return true;
            }
            if (origFitType == RODBARD)
            {
                fitType = RODBARD_INTERNAL;
                return true;
            }
            if (origFitType == POWER_REGRESSION || origFitType == EXP_REGRESSION)
            {
                if (origFitType == POWER_REGRESSION)
                {
                    xDataSave = xData;
                    xData = new double[numPoints];
                }
                yDataSave = yData;
                yData = new double[numPoints];
                ySign = 0;
                numPoints = 0;
                for (int i = 0; i < xData.Length; i++)
                {
                    double y = yDataSave[i];
                    if (origFitType == POWER_REGRESSION)
                    {
                        double x = xDataSave[i];
                        if (x == 0 && y == 0)
                        {
                            restrictPower = true;
                            continue;
                        }
                        if (x <= 0)
                        {
                            errorString = "Cannot fit x<=0";
                            return false;
                        }
                        xData[numPoints] = Math.Log(x);
                    }
                    if (ySign == 0) ySign = signum(y);
                    if (y * ySign <= 0)
                    {
                        errorString = "Cannot fit y=0 or mixture of y>0, y<0";
                        return false;
                    }
                    yData[numPoints] = Math.Log(y * ySign);
                    numPoints++;
                }
                fitType = STRAIGHT_LINE;
            }
            else if (origFitType == RODBARD2)
            {
                xDataSave = xData;
                yDataSave = yData;
                xData = yDataSave;
                yData = xDataSave;
                fitType = RODBARD_INTERNAL;
            }
            return true;
        }

        private void postProcessModifiedFitType(int origFitType)
        {
            if (origFitType == POWER_REGRESSION || origFitType == EXP_REGRESSION)
                finalParams[0] = ySign * Math.Exp(finalParams[0]);
            if (origFitType == GAUSSIAN)
                finalParams[1] += finalParams[0];
            else if (origFitType == RODBARD || origFitType == RODBARD2)
                finalParams[0] += finalParams[3];

            if (xDataSave != null)
            {
                xData = xDataSave;
                numPoints = xData.Length;
            }
            if (yDataSave != null)
                yData = yDataSave;
            fitType = origFitType;
        }

        private static double sqr(double d) => d * d;

        private void settingsDialog()
        {
            if (initialParamVariations == null)
                initialParamVariations = new double[numParams];
            GenericDialog gd = new GenericDialog("Simplex Fitting Options");
            gd.addMessage("Function name: " + getName() + "\nFormula: " + getFormula());
            char pChar = 'a';
            for (int i = 0; i < numParams; i++)
                gd.addNumericField("Initial_" + (char)(pChar + i) + ":", initialParams[i], 2);
            gd.addNumericField("Maximum iterations:", minimizer.getMaxIterations(), 0);
            gd.addNumericField("Number of restarts:", minimizer.getMaxRestarts(), 0);
            gd.addNumericField("Error tolerance [1*10^(-x)]:", -(Math.Log(maxRelError) / Math.Log(10.0)), 0);
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            for (int i = 0; i < numParams; i++)
            {
                double p = gd.getNextNumber();
                if (!double.IsNaN(p))
                {
                    initialParams[i] = p;
                    initialParamVariations[i] = Math.Max(0.01 * p, 0.001 * initialParamVariations[i]);
                }
            }
            double n = gd.getNextNumber();
            if (n > 0) minimizer.setMaxIterations((int)n);
            n = gd.getNextNumber();
            if (n >= 0) minimizer.setMaxRestarts((int)n);
            n = gd.getNextNumber();
            setMaxError(Math.Pow(10.0, -n));
        }

        public static int getMax(double[] array)
        {
            double max = array[0];
            int index = 0;
            for (int i = 1; i < array.Length; i++)
            {
                if (max < array[i])
                {
                    max = array[i];
                    index = i;
                }
            }
            return index;
        }

        public Plot getPlot() => getPlot(100);

        public Plot getPlot(int points)
        {
            const int PLOT_WIDTH = 600, PLOT_HEIGHT = 350;
            double[] x = getXPoints();
            double[] y = getYPoints();
            if (getStatus() == Minimizer.INITIALIZATION_FAILURE)
            {
                Plot errPlot = new Plot(getFormula(), "X", "Y");
                errPlot.setColor(Color.Red, Color.Red);
                errPlot.addPoints(x, y, PlotWindow.CIRCLE);
                errPlot.setColor(Color.Blue);
                errPlot.setFrameSize(PLOT_WIDTH, PLOT_HEIGHT);
                errPlot.addLabel(0.02, 0.1, getName());
                errPlot.addLabel(0.02, 0.2, getStatusString());
                return errPlot;
            }
            int npoints = points;
            if (npoints < x.Length)
                npoints = x.Length;
            if (npoints > 1000)
                npoints = 1000;
            double[] a = Tools.getMinMax(x);
            double xmin = a[0], xmax = a[1];
            if (points == 256)
            {
                npoints = points;
                xmin = 0;
                xmax = 255;
            }
            a = Tools.getMinMax(y);
            double ymin = a[0], ymax = a[1];
            float[] px = new float[npoints];
            float[] py = new float[npoints];
            double inc = (xmax - xmin) / (npoints - 1);
            double tmp = xmin;
            for (int i = 0; i < npoints; i++)
            {
                px[i] = (float)tmp;
                tmp += inc;
            }
            double[] pars = getParams();
            for (int i = 0; i < npoints; i++)
                py[i] = (float)f(pars, px[i]);
            a = Tools.getMinMax(py);
            double dataRange = ymax - ymin;
            ymin = Math.Max(ymin - dataRange, Math.Min(ymin, a[0]));
            ymax = Math.Min(ymax + dataRange, Math.Max(ymax, a[1]));
            Plot plot = new Plot(getFormula(), "X", "Y", px, py);
            plot.setLabel(0, "fit");
            plot.setLimits(xmin, xmax, ymin, ymax);
            plot.setFrameSize(PLOT_WIDTH, PLOT_HEIGHT);
            plot.setColor(Color.Red, Color.Red);
            plot.addPoints(x, y, PlotWindow.CIRCLE);
            plot.setLabel(1, "data");
            plot.setColor(Color.Blue);
            StringBuilder legend = new StringBuilder(100);
            legend.Append(getName()).Append('\n');
            legend.Append(getFormula()).Append('\n');
            double[] p = getParams();
            int n = getNumParams();
            char pChar = 'a';
            for (int i = 0; i < n; i++)
            {
                legend.Append(pChar).Append(" = ").Append(IJ.d2s(p[i], 5, 9)).Append('\n');
                pChar++;
            }
            legend.Append("R^2 = ").Append(IJ.d2s(getRSquared(), 4)).Append('\n');
            plot.addLabel(0.02, 0.1, legend.ToString());
            plot.setColor(Color.Blue);
            return plot;
        }
    }
}
