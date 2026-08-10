using NUnit.Framework;
using Runtime.Game.Card.ResponseCore;

namespace ProjectFallen.Tests.Card
{
    public sealed class CardResponseStackResolverTests
    {
        [Test]
        public void CancelledCancel_RevivesRootCard()
        {
            ResponseStackResolution<int> result = Resolve(
                Root(targetPlayerId: 2),
                Cancel(id: 2, targetEntryId: 1),
                Cancel(id: 3, targetEntryId: 2));

            Assert.That(result.IsCancelled(1), Is.False);
            Assert.That(result.IsCancelled(2), Is.True);
        }

        [Test]
        public void CancelledRedirect_RestoresOriginalTarget()
        {
            ResponseStackResolution<int> result = Resolve(
                Root(targetPlayerId: 2),
                Redirect(id: 2, targetEntryId: 1, targetPlayerId: 3),
                Cancel(id: 3, targetEntryId: 2));

            Assert.That(result.GetSelection(1), Is.EqualTo(2));
        }

        [Test]
        public void RedirectedTargetCancel_CancelsRootNotRedirect()
        {
            ResponseStackResolution<int> result = Resolve(
                Root(targetPlayerId: 2),
                Redirect(id: 2, targetEntryId: 1, targetPlayerId: 3),
                Cancel(id: 3, targetEntryId: 1));

            Assert.That(result.IsCancelled(1), Is.True);
            Assert.That(result.IsCancelled(2), Is.False);
        }

        [Test]
        public void CancelledRootCancel_KeepsRedirectedRootAlive()
        {
            ResponseStackResolution<int> result = Resolve(
                Root(targetPlayerId: 2),
                Redirect(id: 2, targetEntryId: 1, targetPlayerId: 3),
                Cancel(id: 3, targetEntryId: 1),
                Cancel(id: 4, targetEntryId: 3));

            Assert.That(result.IsCancelled(1), Is.False);
            Assert.That(result.GetSelection(1), Is.EqualTo(3));
        }

        [Test]
        public void MultipleRedirects_LatestActiveRedirectWins()
        {
            ResponseStackResolution<int> result = Resolve(
                Root(targetPlayerId: 1),
                Redirect(id: 2, targetEntryId: 1, targetPlayerId: 2),
                Redirect(id: 3, targetEntryId: 1, targetPlayerId: 3));

            Assert.That(result.GetSelection(1), Is.EqualTo(3));
        }

        [Test]
        public void RemainingTime_IsMeasuredFromWindowOpen()
        {
            Assert.That(
                ResponseWindowTiming.GetRemainingSeconds(100d, 105d, 30d),
                Is.EqualTo(25d));
            Assert.That(
                ResponseWindowTiming.GetRemainingSeconds(100d, 131d, 30d),
                Is.Zero);
        }

        private static ResponseStackResolution<int> Resolve(params TestEntry[] entries)
        {
            return CardResponseStackResolver.Resolve(
                entries,
                new ResponseStackResolution<int>(),
                entry => entry.Id,
                entry => entry.Selection,
                (entry, resolution) =>
                {
                    if (entry.Effect == TestEffect.Cancel)
                        resolution.Cancel(entry.TargetEntryId);
                    else if (entry.Effect == TestEffect.Redirect)
                        resolution.Redirect(entry.TargetEntryId, entry.Selection);
                });
        }

        private static TestEntry Root(int targetPlayerId)
        {
            return new TestEntry(1, targetPlayerId, 0, TestEffect.None);
        }

        private static TestEntry Cancel(int id, int targetEntryId)
        {
            return new TestEntry(id, 0, targetEntryId, TestEffect.Cancel);
        }

        private static TestEntry Redirect(
            int id,
            int targetEntryId,
            int targetPlayerId)
        {
            return new TestEntry(
                id,
                targetPlayerId,
                targetEntryId,
                TestEffect.Redirect);
        }

        private enum TestEffect
        {
            None,
            Cancel,
            Redirect,
        }

        private readonly struct TestEntry
        {
            public readonly int Id;
            public readonly int Selection;
            public readonly int TargetEntryId;
            public readonly TestEffect Effect;

            public TestEntry(
                int id,
                int selection,
                int targetEntryId,
                TestEffect effect)
            {
                Id = id;
                Selection = selection;
                TargetEntryId = targetEntryId;
                Effect = effect;
            }
        }
    }
}
