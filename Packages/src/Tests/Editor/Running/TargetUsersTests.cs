using System.Reflection;
using NUnit.Framework;
using UniMutation.Editor.Running;

namespace UniMutation.Editor.Tests.Running
{
    public class TargetUsersTests
    {
        /// <summary>
        /// A test that calls more of an assembly that uses the target than of the target may be about that assembly, also when others stand
        /// between the two.
        /// </summary>
        [TestCase("Game.Shop")]
        [TestCase("Game.Town")]
        public void MostCalledIn_AUserThatIsCalledMore_IsItsName(string user)
        {
            Assert.That(UsersOf("Game").MostCalledIn(new[] { ("Game", 2), (user, 3) }), Is.EqualTo(user));
        }

        /// <summary>
        /// A test that calls the target as much is about the target.
        /// </summary>
        [Test]
        public void MostCalledIn_AUserThatIsCalledAsMuch_IsEmpty()
        {
            Assert.That(UsersOf("Game").MostCalledIn(new[] { ("Game", 3), ("Game.Shop", 3) }), Is.Empty);
        }

        /// <summary>
        /// A test of the target makes what it needs with the assemblies that the target uses, and calls libraries that have nothing to do with
        /// it. However much it calls them, that says nothing.
        /// </summary>
        [TestCase("Common")]
        [TestCase("Library")]
        public void MostCalledIn_AnAssemblyThatDoesNotUseTheTarget_IsEmpty(string other)
        {
            Assert.That(UsersOf("Game").MostCalledIn(new[] { ("Game", 1), (other, 9) }), Is.Empty);
        }

        /// <summary>
        /// Among several users the one that is called most is named, and the first by name when two are called as much, so that the summary
        /// does not change from run to run.
        /// </summary>
        [Test]
        public void MostCalledIn_SeveralUsers_IsTheOneCalledMost()
        {
            Assert.That(UsersOf("Game").MostCalledIn(new[] { ("Game.Shop", 1), ("Game.Town", 2) }), Is.EqualTo("Game.Town"));
            Assert.That(UsersOf("Game").MostCalledIn(new[] { ("Game.Town", 2), ("Game.Shop", 2) }), Is.EqualTo("Game.Shop"));
        }

        /// <summary>
        /// A target that uses another target is one that the run mutates, so a test of it has every reason to notice the mutants. The user of
        /// a target has to be called more than each of them.
        /// </summary>
        [Test]
        public void MostCalledIn_SeveralTargets_ComparesWithTheOneCalledMost()
        {
            Assert.That(UsersOf("Game", "Game.Shop").MostCalledIn(new[] { ("Game", 1), ("Game.Shop", 3) }), Is.Empty);
            Assert.That(UsersOf("Game", "Game.Shop").MostCalledIn(new[] { ("Game", 1), ("Game.Shop", 3), ("Game.Town", 2) }), Is.Empty);
            Assert.That(UsersOf("Game", "Game.Shop").MostCalledIn(new[] { ("Game", 1), ("Game.Shop", 3), ("Game.Town", 4) }), Is.EqualTo("Game.Town"));
        }

        /// <summary>
        /// A test that calls nothing is about no assembly.
        /// </summary>
        [Test]
        public void MostCalledIn_NoCalls_IsEmpty()
        {
            Assert.That(UsersOf("Game").MostCalledIn(new (string, int)[0]), Is.Empty);
        }

        /// <summary>
        /// Which assembly uses which is read from the loaded ones. These tests use NUnit, which does not use them.
        /// </summary>
        [Test]
        public void FromLoaded_ReadsWhatTheAssembliesUse()
        {
            string tests = Assembly.GetExecutingAssembly().GetName().Name;
            string library = typeof(Assert).Assembly.GetName().Name;

            Assert.That(TargetUsers.FromLoaded(new[] { library }).MostCalledIn(new[] { (tests, 1) }), Is.EqualTo(tests));
            Assert.That(TargetUsers.FromLoaded(new[] { tests }).MostCalledIn(new[] { (library, 1) }), Is.Empty);
        }

        // The town uses the shop, which uses the game, which uses common code. All of them use a library.
        private static TargetUsers UsersOf(params string[] targets)
        {
            return new TargetUsers(targets, new[]
            {
                ("Game.Town", "Game.Shop"), ("Game.Shop", "Game"), ("Game", "Common"),
                ("Game.Town", "Library"), ("Game.Shop", "Library"), ("Game", "Library"), ("Common", "Library"),
            });
        }
    }
}
