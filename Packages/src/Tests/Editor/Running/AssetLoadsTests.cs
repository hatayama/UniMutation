using System;
using System.Reflection;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class AssetLoadsTests
    {
        /// <summary>
        /// Methods that load an asset are known by the start of their full names, because there are many of each kind.
        /// </summary>
        [TestCase("System.Math.Ma", ExpectedResult = true)]
        [TestCase("System.Math.Max", ExpectedResult = true)]
        [TestCase("System.Math.Min", ExpectedResult = false)]
        [TestCase("System.Math.ma", ExpectedResult = false)]
        [TestCase("Math.Max", ExpectedResult = false)]
        public bool AreAmong_ComparesTheStartOfTheFullName(string loading)
        {
            AssetLoads loads = new AssetLoads(new[] { "Any.Other", loading });

            return loads.AreAmong(new MethodBase[] { typeof(GC).GetMethod(nameof(GC.Collect), Type.EmptyTypes), Max() });
        }

        /// <summary>
        /// A test that calls nothing loads nothing.
        /// </summary>
        [Test]
        public void AreAmong_NoMethods_IsFalse()
        {
            Assert.That(new AssetLoads(new[] { "System.Math.Max" }).AreAmong(Array.Empty<MethodBase>()), Is.False);
        }

        private static MethodInfo Max()
        {
            return typeof(Math).GetMethod(nameof(Math.Max), new[] { typeof(int), typeof(int) });
        }
    }
}
