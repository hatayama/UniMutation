using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace UniMutation.Launcher.Tests
{
    [TestClass]
    public class ProcessFamilyTests
    {
        /// <summary>
        /// The processes that a child starts belong to the family too.
        /// </summary>
        [TestMethod]
        public void Collect_FollowsTheChildrenOfChildren()
        {
            Dictionary<int, int[]> children = new Dictionary<int, int[]> { [1] = new[] { 2, 3 }, [3] = new[] { 4 }, [8] = new[] { 9 } };

            ProcessFamily.Collect(1, Children(children)).ShouldBe(new[] { 1, 2, 3, 4 }, ignoreOrder: true);
        }

        /// <summary>
        /// Ids are given out again, so a process can seem to be above itself. The search ends all the same.
        /// </summary>
        [TestMethod]
        public void Collect_CircleOfParents_Ends()
        {
            Dictionary<int, int[]> children = new Dictionary<int, int[]> { [1] = new[] { 2 }, [2] = new[] { 1, 2 } };

            ProcessFamily.Collect(1, Children(children)).ShouldBe(new[] { 1, 2 }, ignoreOrder: true);
        }

        private static Func<int, IEnumerable<int>> Children(Dictionary<int, int[]> children)
        {
            return parent => children.TryGetValue(parent, out int[]? own) ? own : Array.Empty<int>();
        }
    }
}
