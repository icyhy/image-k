using System;
using System.Threading;
using System.Threading.Tasks;

namespace ImageK.Util
{
    public class ThreadUtil
    {
        /** Start all given threads and wait on each of them until all are done.
         * From Stephan Preibisch's Multithreading.java class.
         */
        public static void startAndJoin(Thread[] threads)
        {
            for (int ithread = 0; ithread < threads.Length; ++ithread)
            {
                threads[ithread].Priority = ThreadPriority.Normal;
                threads[ithread].Start();
            }

            try
            {
                for (int ithread = 0; ithread < threads.Length; ++ithread)
                {
                    threads[ithread].Join();
                }
            }
            catch (ThreadInterruptedException ie)
            {
                throw new Exception(ie.Message, ie);
            }
        }

        public static Thread[] createThreadArray(int nb)
        {
            if (nb == 0)
            {
                nb = getNbCpus();
            }
            return new Thread[nb];
        }

        public static Thread[] createThreadArray()
        {
            return createThreadArray(0);
        }

        public static int getNbCpus()
        {
            return Environment.ProcessorCount;
        }

        /** Starts all callables for parallel execution and waits until each of them has finished.
         * If the array size is 1, the callable is executed in the current thread.
         */
        public static Task<T>[] startAndJoin<T>(Func<T>[] callables)
        {
            if (callables.Length == 1)
            {
                T callResult = default!;
                try
                {
                    callResult = callables[0]();
                }
                catch (Exception e)
                {
                    IJ.handleException(e);
                }
                return new[] { Task.FromResult(callResult) };
            }
            else
            {
                Task<T>[] tasks = start(callables);
                joinAll(tasks);
                return tasks;
            }
        }

        /** Starts all actions for parallel execution and waits until each of them has finished. */
        public static Task[] startAndJoin(Action[] actions)
        {
            if (actions.Length == 1)
            {
                try
                {
                    actions[0]();
                }
                catch (Exception e)
                {
                    IJ.handleException(e);
                }
                return new[] { Task.CompletedTask };
            }
            else
            {
                Task[] tasks = start(actions);
                joinAll(tasks);
                return tasks;
            }
        }

        /** Starts all callables for parallel execution without waiting for results. */
        public static Task<T>[] start<T>(Func<T>[] callables)
        {
            Task<T>[] tasks = new Task<T>[callables.Length];
            for (int i = 0; i < callables.Length; i++)
            {
                Func<T> fn = callables[i];
                tasks[i] = Task.Run(fn);
            }
            return tasks;
        }

        /** Starts all actions for parallel execution without waiting for results. */
        public static Task[] start(Action[] actions)
        {
            Task[] tasks = new Task[actions.Length];
            for (int i = 0; i < actions.Length; i++)
            {
                Action act = actions[i];
                tasks[i] = Task.Run(act);
            }
            return tasks;
        }

        /** Waits for completion of all Tasks. */
        public static void joinAll<T>(Task<T>[] tasks)
        {
            for (int i = 0; i < tasks.Length; i++)
            {
                try
                {
                    tasks[i].Wait();
                }
                catch (AggregateException ae)
                {
                    foreach (var inner in ae.InnerExceptions)
                    {
                        if (inner is not TaskCanceledException && inner is not OperationCanceledException)
                            IJ.log("Error in thread called by " + Thread.CurrentThread.Name + ":\n" + inner);
                    }
                }
                catch (Exception eOther)
                {
                    IJ.log("Error in thread called by " + Thread.CurrentThread.Name + ":\n" + eOther);
                }
            }
        }

        /** Waits for completion of all Tasks. */
        public static void joinAll(Task[] tasks)
        {
            for (int i = 0; i < tasks.Length; i++)
            {
                try
                {
                    tasks[i].Wait();
                }
                catch (AggregateException ae)
                {
                    foreach (var inner in ae.InnerExceptions)
                    {
                        if (inner is not TaskCanceledException && inner is not OperationCanceledException)
                            IJ.log("Error in thread called by " + Thread.CurrentThread.Name + ":\n" + inner);
                    }
                }
                catch (Exception eOther)
                {
                    IJ.log("Error in thread called by " + Thread.CurrentThread.Name + ":\n" + eOther);
                }
            }
        }
    }
}
