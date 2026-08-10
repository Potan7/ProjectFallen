using System;
using System.Collections.Generic;

namespace Runtime.Game.Card.ResponseCore
{
    public class ResponseStackResolution<TSelection>
    {
        private readonly HashSet<int> _cancelledEntryIds = new();
        private readonly HashSet<int> _redirectedEntryIds = new();
        private readonly Dictionary<int, TSelection> _selections = new();

        public void Register(int entryId, TSelection selection)
        {
            _selections[entryId] = selection;
        }

        public bool IsCancelled(int entryId)
        {
            return _cancelledEntryIds.Contains(entryId);
        }

        public void Cancel(int entryId)
        {
            _cancelledEntryIds.Add(entryId);
        }

        public TSelection GetSelection(int entryId)
        {
            return _selections.TryGetValue(entryId, out TSelection selection)
                ? selection
                : default;
        }

        public void Redirect(int entryId, TSelection selection)
        {
            // 최신 카운터부터 역순 적용하므로 처음 살아남은 대상 변경이 최종 결과입니다.
            if (_redirectedEntryIds.Add(entryId))
                _selections[entryId] = selection;
        }
    }

    public static class CardResponseStackResolver
    {
        public static TResolution Resolve<TEntry, TSelection, TResolution>(
            IReadOnlyList<TEntry> entries,
            TResolution resolution,
            Func<TEntry, int> getEntryId,
            Func<TEntry, TSelection> getSelection,
            Action<TEntry, TResolution> applyResponse)
            where TResolution : ResponseStackResolution<TSelection>
        {
            for (int i = 0; i < entries.Count; i++)
                resolution.Register(getEntryId(entries[i]), getSelection(entries[i]));

            // 최신 카운터부터 적용해야 무효화된 카운터의 변경이 실행되지 않습니다.
            for (int i = entries.Count - 1; i > 0; i--)
            {
                TEntry entry = entries[i];
                if (!resolution.IsCancelled(getEntryId(entry)))
                    applyResponse(entry, resolution);
            }

            return resolution;
        }
    }

    public static class ResponseWindowTiming
    {
        public static double GetRemainingSeconds(
            double openedAt,
            double now,
            double durationSeconds)
        {
            double elapsed = Math.Max(0d, now - openedAt);
            return Math.Max(0d, durationSeconds - elapsed);
        }
    }
}
