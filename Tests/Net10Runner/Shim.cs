using System;
using System.Collections.Generic;

namespace nanoFramework.TestFramework
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class TestClassAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class TestMethodAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class SetupAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class CleanupAttribute : Attribute { }

    public static class OutputHelper
    {
        public static void WriteLine(string message) { Console.WriteLine(message); }
    }

    public class AssertFailedException : Exception
    {
        public AssertFailedException(string message) : base(message) { }
    }

    public static class Assert
    {
        private static void Fail(string what, string message) { throw new AssertFailedException(what + (message != null ? ": " + message : "")); }

        public static void IsTrue(bool condition, string message = null) { if (!condition) Fail("Assert.IsTrue failed", message); }
        public static void IsFalse(bool condition, string message = null) { if (condition) Fail("Assert.IsFalse failed", message); }
        public static void IsNull(object value, string message = null) { if (value != null) Fail("Assert.IsNull failed", message); }
        public static void IsNotNull(object value, string message = null) { if (value == null) Fail("Assert.IsNotNull failed", message); }
        public static void AreSame(object expected, object actual, string message = null) { if (!ReferenceEquals(expected, actual)) Fail("Assert.AreSame failed", message); }
        public static void AreNotSame(object expected, object actual, string message = null) { if (ReferenceEquals(expected, actual)) Fail("Assert.AreNotSame failed", message); }
        public static void AreEqual(int expected, int actual, string message = null) { if (expected != actual) Fail("Assert.AreEqual failed: expected " + expected + " actual " + actual, message); }
        public static void AreEqual(long expected, long actual, string message = null) { if (expected != actual) Fail("Assert.AreEqual failed: expected " + expected + " actual " + actual, message); }
        public static void AreEqual(double expected, double actual, string message = null) { if (expected != actual) Fail("Assert.AreEqual failed: expected " + expected + " actual " + actual, message); }
        public static void AreEqual(bool expected, bool actual, string message = null) { if (expected != actual) Fail("Assert.AreEqual failed: expected " + expected + " actual " + actual, message); }
        public static void AreEqual(string expected, string actual, string message = null) { if (!string.Equals(expected, actual)) Fail("Assert.AreEqual failed: expected '" + expected + "' actual '" + actual + "'", message); }
        public static void AreEqual(object expected, object actual, string message = null) { if (!Equals(expected, actual)) Fail("Assert.AreEqual failed: expected " + expected + " actual " + actual, message); }
        public static void AreNotEqual(int expected, int actual, string message = null) { if (expected == actual) Fail("Assert.AreNotEqual failed", message); }
        public static void IsInstanceOfType(object value, Type type, string message = null)
        {
            if (value == null || !type.IsInstanceOfType(value)) Fail("Assert.IsInstanceOfType failed: " + (value == null ? "null" : value.GetType().FullName) + " is not " + type.FullName, message);
        }
        public static void IsNotInstanceOfType(object value, Type type, string message = null)
        {
            if (value != null && type.IsInstanceOfType(value)) Fail("Assert.IsNotInstanceOfType failed", message);
        }
        public static void ThrowsException(Type exceptionType, Action action, string message = null)
        {
            try { action(); } catch (Exception e) { if (exceptionType.IsInstanceOfType(e)) return; Fail("Assert.ThrowsException failed: got " + e.GetType().FullName, message); }
            Fail("Assert.ThrowsException failed: nothing thrown", message);
        }
    }
}
