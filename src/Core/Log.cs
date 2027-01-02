using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    internal class Log
    {
        private static Dictionary<string, Stopwatch> alltimers = new Dictionary<string, Stopwatch>();
        private static Stopwatch myWatch = null;
        private static float lastLog = 0f;

        /// <summary>
        /// Are KK's debug messages logged? Always in a debug build, otherwise with the debug mode setting
        /// </summary>
        internal static bool LogDebugMessages
        {
            get
            {
#if DEBUG
                return true;
#else
                return DebugMode;
#endif
            }
        }

        private static bool DebugMode => KerbalKonstructs.instance != null && KerbalKonstructs.instance.debugMode;

        // [class] method of the code that logs; skip: calls between it and this method (without the source file, that is slow).
        // This and the methods that use it aren't inlined: it counts the calls
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string Source(int skip)
        {
            System.Reflection.MethodBase method = new StackFrame(skip + 1, false).GetMethod();
            return "KK: [" + method?.DeclaringType?.Name + "] " + method?.Name + ": ";
        }

        /// <summary>
        /// log a normal message, if dbug is aktivated
        /// </summary>
        /// <param name="message"></param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Debug(string message)
        {
            if (DebugMode)
            {
                UnityEngine.Debug.Log(Source(1) + message);
            }
        }

        /// <summary>
        /// Logs a unity debug message to the User
        /// </summary>
        /// <param name="message"></param>
        internal static void UserInfo(string message)
        {
            UnityEngine.Debug.Log("KK: " + message);
        }

        /// <summary>
        /// Logs a unity Warning message to the User
        /// </summary>
        /// <param name="message"></param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void UserWarning(string message)
        {
            UnityEngine.Debug.LogWarning(Source(1) + message);
        }

        /// <summary>
        /// Logs a unity Error message to the User
        /// </summary>
        /// <param name="message"></param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void UserError(string message)
        {
            UnityEngine.Debug.LogError(Source(1) + message);
        }

        /// <summary>
        /// Logs a unity debug message (see LogDebugMessages)
        /// </summary>
        /// <param name="message"></param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Normal(string message, int skip = 1)
        {
            if (LogDebugMessages)
            {
                UnityEngine.Debug.Log(Source(skip) + message);
            }
        }

        /// <summary>
        /// logs a warning message (see LogDebugMessages)
        /// </summary>
        /// <param name="message"></param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Warning(string message)
        {
            if (LogDebugMessages)
            {
                UnityEngine.Debug.LogWarning(Source(1) + message);
            }
        }

        /// <summary>
        /// Logs a error message, in all builds
        /// </summary>
        /// <param name="message"></param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Error(string message)
        {
            UnityEngine.Debug.LogError(Source(1) + message);
        }

        /// <summary>
        /// prints the current call-trace to the debug log
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Trace()
        {
            StackTrace t = new StackTrace(); Log.Normal(t.ToString(), 2);
        }

        /// <summary>
        /// Starts a Stopwatch timer with the id = string
        /// </summary>
        /// <param name="id"></param>
        internal static void PerfStart(string id = "default")
        {
            myWatch = new Stopwatch();

            if (alltimers.ContainsKey(id))
            {
                alltimers.Remove(id);
            }
            alltimers.Add(id, myWatch);
            myWatch.Start();
        }

        /// <summary>
        /// resets the Stopwatchtimer with the (string)id and prints the result.
        /// </summary>
        /// <param name="id"></param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PerfStop(string id = "default")
        {
            if (alltimers.TryGetValue(id, out myWatch))
            {
                myWatch.Stop();
                Log.Normal("Stopwatch: \"" + id + "\" elapsed time: " + myWatch.Elapsed, 2);
                myWatch.Reset();
                alltimers.Remove(id);
            }
        }

        /// <summary>
        /// Pauses the timer with the id
        /// </summary>
        /// <param name="id"></param>
        internal static void PerfPause(string id = "default")
        {
            if (alltimers.TryGetValue(id, out myWatch))
            {
                myWatch.Stop();
            }
        }

        /// <summary>
        /// resumes the timer
        /// </summary>
        /// <param name="id"></param>
        internal static void PerfContinue(string id = "default")
        {
            if (alltimers.TryGetValue(id, out myWatch))
            {
                myWatch.Start();
            }
        }

        /// <summary>
        /// Prints out a message only every x seconds.
        /// </summary>
        /// <param name="message"></param>
        /// <param name="delay"></param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void NoSpam(string message, float delay = 1)
        {
            if ((Time.time - lastLog) > delay)
            {
                lastLog = Time.time;
                Log.Normal(message, 2);
            }
        }


    }
}
