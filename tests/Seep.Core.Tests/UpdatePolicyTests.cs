using Seep.Core.Config;

namespace Seep.Core.Tests
{
    public sealed class UpdatePolicyTests
    {
        private const int Version = 7, Today = 100;

        private static UpdateAdvice Decide(int priority = 0, bool available = true, bool downloading = false, bool downloaded = false, int laterVersion = 0, int laterDay = 0) =>
            UpdatePolicy.Decide(new UpdateState(available, downloading, downloaded, Version, priority), laterVersion, laterDay, Today);

        [Test]
        public void TheLatestVersionIsNeverDisturbed() => Assert.That(Decide(priority: 5, available: false), Is.EqualTo(UpdateAdvice.None));

        [TestCase(0, ExpectedResult = UpdateAdvice.Offer)]
        [TestCase(3, ExpectedResult = UpdateAdvice.Offer)]
        [TestCase(4, ExpectedResult = UpdateAdvice.Require)]
        [TestCase(5, ExpectedResult = UpdateAdvice.Require)]
        public UpdateAdvice ThePriorityDecidesWhetherItCanWait(int priority) => Decide(priority);

        [TestCase(Version, Today, ExpectedResult = UpdateAdvice.None)]
        [TestCase(Version, Today - 2, ExpectedResult = UpdateAdvice.None)]
        [TestCase(Version, Today - 3, ExpectedResult = UpdateAdvice.Offer)]
        [TestCase(Version - 1, Today, ExpectedResult = UpdateAdvice.Offer, Description = "a newer version is news again")]
        [TestCase(Version, Today + 50, ExpectedResult = UpdateAdvice.Offer, Description = "the clock was set back")]
        public UpdateAdvice LaterKeepsQuietForThreeDays(int laterVersion, int laterDay) => Decide(laterVersion: laterVersion, laterDay: laterDay);

        [Test]
        public void ACriticalVersionCannotBePutOff() => Assert.That(Decide(priority: 5, laterVersion: Version, laterDay: Today), Is.EqualTo(UpdateAdvice.Require));

        [Test]
        public void ADownloadIsNotOfferedAgainButInstalledWhenReady() =>
            Assert.That((Decide(downloading: true), Decide(downloaded: true, laterVersion: Version, laterDay: Today)), Is.EqualTo((UpdateAdvice.None, UpdateAdvice.Install)));
    }
}
