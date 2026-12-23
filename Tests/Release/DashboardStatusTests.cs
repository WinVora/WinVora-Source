using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests
{
    [TestClass]
    public sealed class DashboardStatusTests
    {
        private const long Gb = 1024L * 1024 * 1024;

        private static DashboardStatus Evaluate(int? updates = 0, bool checking = false,
            SecurityHealthState security = SecurityHealthState.Active, bool lowSpace = false) =>
            DashboardStatusEvaluator.Evaluate(updates, checking, security, lowSpace);

        [TestMethod]
        public void AllGoodNeedsEveryCheckToSucceed()
        {
            Assert.AreEqual(new DashboardStatus(DashboardStatusLevel.Good, "Dash.AllGood", DashboardNextStep.None), Evaluate());
            Assert.AreNotEqual(DashboardStatusLevel.Good, Evaluate(updates: null).Level);
            Assert.AreNotEqual(DashboardStatusLevel.Good, Evaluate(updates: null, checking: true).Level);
            Assert.AreNotEqual(DashboardStatusLevel.Good, Evaluate(security: SecurityHealthState.Unknown).Level);
            Assert.AreNotEqual(DashboardStatusLevel.Good, Evaluate(lowSpace: true).Level);
        }

        [TestMethod]
        public void MostUrgentPointDecidesTheNextStep()
        {
            Assert.AreEqual(DashboardNextStep.ShowSecurity, Evaluate(3, security: SecurityHealthState.Problem, lowSpace: true).NextStep);
            Assert.AreEqual(DashboardNextStep.FreeSpace, Evaluate(3, lowSpace: true).NextStep);
            Assert.AreEqual(DashboardNextStep.ShowUpdates, Evaluate(3, security: SecurityHealthState.Unknown).NextStep);
            Assert.AreEqual(DashboardNextStep.ShowSecurity, Evaluate(security: SecurityHealthState.Unknown).NextStep);
        }

        [TestMethod]
        public void RunningCheckOffersNoSecondCheck()
        {
            Assert.AreEqual(DashboardNextStep.None, Evaluate(updates: null, checking: true).NextStep);
            Assert.AreEqual(DashboardNextStep.CheckUpdates, Evaluate(updates: null).NextStep);
        }

        [TestMethod]
        public void SingleUpdateHasItsOwnTitle()
        {
            Assert.AreEqual("Dash.TitleOneUpdate", Evaluate(1).TitleKey);
            Assert.AreEqual("Dash.TitleUpdates", Evaluate(2).TitleKey);
        }

        [TestMethod]
        public void LowSpaceUsesPercentAndAbsoluteLimit()
        {
            Assert.IsFalse(DashboardStatusEvaluator.IsLowSpace(427 * Gb, 930 * Gb));
            Assert.IsTrue(DashboardStatusEvaluator.IsLowSpace(100 * Gb, 930 * Gb));
            Assert.IsTrue(DashboardStatusEvaluator.IsLowSpace(14 * Gb, 60 * Gb));
            Assert.IsFalse(DashboardStatusEvaluator.IsLowSpace(0, 0));
            Assert.AreEqual(75, DashboardStatusEvaluator.UsedPercent(25, 100));
            Assert.AreEqual(0, DashboardStatusEvaluator.UsedPercent(0, 0));
        }
    }
}
