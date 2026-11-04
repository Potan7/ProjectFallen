using System.Collections.Generic;
using System.Text;
using Runtime.Game.Card;
using Runtime.Game.Network;
using Runtime.Game.Serialization;
using Runtime.Shared;

namespace Runtime.Game.GameFlow
{
    public sealed class GameLogService
    {
        private sealed class LogEntry
        {
            public int EntryId;
            public int PlayerId;
            public CardData Card;
            public CardUseSelection Selection;
            public int ResponseTargetEntryId;
            public bool IsTrapTrigger;
        }

        private readonly NetworkSession _session;
        private readonly Dictionary<int, List<LogEntry>> _chains = new();

        public GameLogService(NetworkSession session)
        {
            _session = session;
        }

        public void Begin(
            int cardPlayId,
            int entryId,
            int playerId,
            CardData card,
            CardUseSelection selection,
            bool isTrapTrigger)
        {
            _chains[cardPlayId] = new List<LogEntry>
            {
                new()
                {
                    EntryId = entryId,
                    PlayerId = playerId,
                    Card = card,
                    Selection = selection,
                    ResponseTargetEntryId = -1,
                    IsTrapTrigger = isTrapTrigger,
                },
            };
        }

        public void AddCounter(
            int cardPlayId,
            int entryId,
            int playerId,
            CardData card,
            CardUseSelection selection,
            int responseTargetEntryId)
        {
            if (!_chains.TryGetValue(cardPlayId, out List<LogEntry> chain))
                return;

            chain.Add(new LogEntry
            {
                EntryId = entryId,
                PlayerId = playerId,
                Card = card,
                Selection = selection,
                ResponseTargetEntryId = responseTargetEntryId,
            });
        }

        public void BroadcastResolved(
            int cardPlayId,
            CardResponseResolution resolution,
            INetworkGameStateBroadcaster broadcaster)
        {
            if (!_chains.TryGetValue(cardPlayId, out List<LogEntry> chain) ||
                chain.Count == 0 ||
                resolution == null ||
                broadcaster == null)
            {
                return;
            }

            _chains.Remove(cardPlayId);
            string summary = Format(chain, resolution);
            broadcaster.BroadcastCardChainResolved(cardPlayId, summary, FormatResult(chain[0], resolution));
        }

        public void Discard(int cardPlayId)
        {
            _chains.Remove(cardPlayId);
        }

        public string DiceRolled(int playerId, int rawResult, int resolvedResult)
        {
            return rawResult == resolvedResult
                ? $"[주사위] {Player(playerId)} → {resolvedResult}"
                : $"[주사위] {Player(playerId)} → {rawResult}, 최종 결과 {resolvedResult}";
        }

        public string TurnStarted(int playerId)
        {
            return $"[턴 시작] {Player(playerId)}";
        }

        public string CardAcquired(int playerId)
        {
            // 손패의 카드 종류는 소유자 외에는 공개하지 않습니다.
            return $"[카드 획득] {Player(playerId)}이(가) 카드 1장을 획득";
        }

        public string Movement(in PlayerMovementData movement)
        {
            string type = movement.MoveType switch
            {
                MovementType.Teleport => "순간이동",
                MovementType.Slide => "밀려남",
                _ => "이동",
            };
            return $"[{type}] {Player(movement.PlayerId)}: " +
                   $"{movement.FromIndex + 1}번 칸 → {movement.ToIndex + 1}번 칸";
        }

        public string Victory(int playerId)
        {
            return $"[게임 종료] {Player(playerId)} 승리";
        }

        public string TrapPlaced(ArmedTrapInstance trap)
        {
            string owner = Player(trap.OwnerPlayerId);
            if (trap.Definition.visibility != TrapVisibility.Public)
                return $"[함정 설치] {owner}이(가) 비공개 함정을 설치";

            return trap.Binding.Kind == TrapBindingKind.BoardTile
                ? $"[함정 설치] {owner} → {Player(trap.Binding.PlayerId)}의 " +
                  $"{trap.Binding.TileIndex + 1}번 칸"
                : $"[함정 설치] {owner}이(가) 공개 함정을 설치";
        }

        public string TrapRemoved(ArmedTrapInstance trap)
        {
            return $"[함정 소멸] {Player(trap.OwnerPlayerId)}의 함정";
        }

        private string Format(
            IReadOnlyList<LogEntry> chain,
            CardResponseResolution resolution)
        {
            LogEntry root = chain[0];
            var text = new StringBuilder();
            text.Append(root.IsTrapTrigger ? "[함정 발동] " : "[카드 사용] ")
                .Append(Player(root.PlayerId))
                .Append(" - ")
                .Append(CardName(root.Card, root.IsTrapTrigger))
                .Append(" → ")
                .Append(Target(root.Selection));

            string effect = !root.IsTrapTrigger && root.Card.concealUseAnnouncement
                ? "???"
                : string.IsNullOrWhiteSpace(root.Card.cardLogDescription)
                ? string.IsNullOrWhiteSpace(root.Card.cardDetailedDescription)
                    ? root.Card.cardDescription
                    : root.Card.cardDetailedDescription
                : root.Card.cardLogDescription;
            if (!string.IsNullOrWhiteSpace(effect))
                text.Append("\n효과: ").Append(effect);

            if (chain.Count > 1)
            {
                text.Append("\n카운터 체인:");
                for (int i = 1; i < chain.Count; i++)
                {
                    LogEntry counter = chain[i];
                    LogEntry target = Find(chain, counter.ResponseTargetEntryId);
                    text.Append("\n  ").Append(i).Append(". ")
                        .Append(Player(counter.PlayerId)).Append(" - ")
                        .Append(CardName(counter.Card)).Append(" → ");

                    if (resolution.IsCancelled(counter.EntryId))
                    {
                        text.Append("무효화됨");
                        continue;
                    }

                    AppendCounterResult(text, counter, target, resolution);
                }
            }

            text.Append("\n최종 결과: ").Append(FormatResult(root, resolution));

            return text.ToString();
        }

        private string FormatResult(LogEntry root, CardResponseResolution resolution)
        {
            string cardName = CardName(root.Card, root.IsTrapTrigger);
            return resolution.IsCancelled(root.EntryId)
                ? $"{cardName} 무효화"
                : $"{cardName} → {Target(resolution.GetSelection(root.EntryId))}";
        }

        private void AppendCounterResult(
            StringBuilder text,
            LogEntry counter,
            LogEntry target,
            CardResponseResolution resolution)
        {
            string targetName = target?.Card == null
                ? "대상 카드"
                : CardName(target.Card, target.IsTrapTrigger);
            bool appended = false;
            for (int i = 0; i < (counter.Card.responseEffects?.Count ?? 0); i++)
            {
                if (appended)
                    text.Append(", ");

                if (counter.Card.responseEffects[i] is CancelCardResponseEffect)
                {
                    text.Append(targetName).Append(" 무효화");
                }
                else if (counter.Card.responseEffects[i] is RedirectCardResponseEffect)
                {
                    CardUseSelection redirected = target != null
                        ? resolution.GetSelection(target.EntryId)
                        : counter.Selection;
                    text.Append(targetName).Append(" 대상 변경 → ").Append(Target(redirected));
                }
                else
                {
                    text.Append("효과 적용");
                }

                appended = true;
            }

            if (!appended)
                text.Append("효과 적용");
        }

        private static LogEntry Find(IReadOnlyList<LogEntry> chain, int entryId)
        {
            for (int i = 0; i < chain.Count; i++)
            {
                if (chain[i].EntryId == entryId)
                    return chain[i];
            }

            return null;
        }

        private static string CardName(CardData card, bool isRevealed = false)
        {
            return !isRevealed && card.concealUseAnnouncement ? "???" : card.cardName;
        }

        private string Player(int playerId)
        {
            PlayerInfo[] players = _session.PlayerInfos;
            for (int i = 0; i < (players?.Length ?? 0); i++)
            {
                if (players[i].PlayerId == playerId)
                    return $"{players[i].PlayerName} (P{players[i].PlayOrder + 1})";
            }

            return $"Player {playerId + 1}";
        }

        private string Target(CardUseSelection selection)
        {
            string player = Player(selection.PlayerId);
            return selection.TileIndex >= 0
                ? $"{player}의 {selection.TileIndex + 1}번 칸"
                : player;
        }
    }
}
