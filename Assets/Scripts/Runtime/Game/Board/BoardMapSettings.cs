using System;
using System.Collections.Generic;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Serialization;
using UnityEngine;

namespace Runtime.Game.Board
{
    [CreateAssetMenu(
        fileName = "BoardMapSettings",
        menuName = "Project Fallen/Board Map Settings")]
    public sealed class BoardMapSettings : ScriptableObject
    {
        [Min(8)]
        [Tooltip("전체 칸 수. 정사각형 배치를 위해 4의 배수로 올림합니다.")]
        [SerializeField] private int trackLength = 50;

        [Min(0)]
        [Tooltip("출발·결승 사이에 고른 간격으로 배치할 와일드 카드 타일 수입니다.")]
        [SerializeField] private int wildTileCount = 3;

        [SerializeReference]
        private List<BoardSlotDefinition> slots = new()
        {
            new NormalBoardSlotDefinition(70),
            new DrawBoardSlotDefinition(20),
            new DrawBoardSlotDefinition(5, CardPoolIds.WildOnly),
            new MoveBoardSlotDefinition(-1, 5),
            new MoveBoardSlotDefinition(1, 5),
        };

        // 네 변에 같은 수의 칸과 꼭짓점 타일을 배치합니다.
        public int TrackLength => Mathf.Max(8, Mathf.CeilToInt(trackLength / 4f) * 4);
        public int WildTileCount => Mathf.Clamp(wildTileCount, 0, TrackLength - 2);

        public DrawBoardSlotDefinition WildDrawSlot =>
            slots?.Find(slot => slot is DrawBoardSlotDefinition draw && draw.IsWildDraw)
                as DrawBoardSlotDefinition;

        public BoardSlotDefinition Select(System.Random random)
        {
            if (slots == null || slots.Count == 0)
                return null;

            int totalWeight = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && !(slots[i] is DrawBoardSlotDefinition draw && draw.IsWildDraw))
                    totalWeight += slots[i].Weight;
            }

            if (totalWeight <= 0)
                return null;

            int value = random.Next(totalWeight);
            for (int i = 0; i < slots.Count; i++)
            {
                BoardSlotDefinition slot = slots[i];
                if (slot == null || slot is DrawBoardSlotDefinition draw && draw.IsWildDraw)
                    continue;

                value -= slot.Weight;
                if (value < 0)
                    return slot;
            }

            return null;
        }
    }

    [Serializable]
    public abstract class BoardSlotDefinition
    {
        [Min(0)]
        [SerializeField] private int weight = 1;
        [SerializeField] private Color displayColor = Color.gray;
        [SerializeField] private GameObject markerPrefab;
        [TextArea(2, 4)]
        [SerializeField] private string description;

        public int Weight => Mathf.Max(0, weight);
        public Color DisplayColor => displayColor;
        public GameObject MarkerPrefab => markerPrefab;
        public string Description => description;

        protected BoardSlotDefinition()
        {
        }

        protected BoardSlotDefinition(
            int weight,
            Color displayColor,
            string description)
        {
            this.weight = weight;
            this.displayColor = displayColor;
            this.description = description;
        }

        public abstract void Resolve(in BoardSlotContext context);
    }

    [Serializable]
    public sealed class NormalBoardSlotDefinition : BoardSlotDefinition
    {
        public NormalBoardSlotDefinition()
        {
        }

        public NormalBoardSlotDefinition(int weight)
            : base(
                weight,
                new Color(0.75f, 0.75f, 0.75f),
                "아무 효과도 없습니다.")
        {
        }

        public override void Resolve(in BoardSlotContext context)
        {
        }
    }

    [Serializable]
    public sealed class DrawBoardSlotDefinition : BoardSlotDefinition
    {
        [Min(1)]
        [SerializeField] private int drawCount = 1;
        [SerializeField] private string drawPoolId = CardPoolIds.EffectDraw;

        public bool IsWildDraw => drawPoolId == CardPoolIds.WildOnly;

        public DrawBoardSlotDefinition()
        {
        }

        public DrawBoardSlotDefinition(int weight, string drawPoolId = CardPoolIds.EffectDraw)
            : base(
                weight,
                drawPoolId == CardPoolIds.WildOnly
                    ? new Color(0.75f, 0.35f, 1f)
                    : new Color(0.2f, 0.65f, 1f),
                drawPoolId == CardPoolIds.WildOnly
                    ? "와일드 카드를 1장 획득합니다."
                    : "카드를 1장 추가로 뽑습니다.")
        {
            // 같은 서버 지급 경로를 사용하며 획득 풀만 타일 설정으로 구분합니다.
            this.drawPoolId = drawPoolId;
        }

        public override void Resolve(in BoardSlotContext context)
        {
            if (!context.Players.TryGet(context.PlayerId, out NetworkPlayer player))
                return;

            for (int i = 0; i < drawCount; i++)
            {
                if (context.Cards.TryDrawCard(drawPoolId, out string namespaceId))
                    player.ServerAddCard(namespaceId);
            }
        }
    }

    [Serializable]
    public sealed class MoveBoardSlotDefinition : BoardSlotDefinition
    {
        [SerializeField] private int moveAmount = 1;
        [SerializeField] private MovementType movementType = MovementType.Slide;
        [SerializeField] private bool triggerDestinationSlot;

        public MoveBoardSlotDefinition()
        {
        }

        public MoveBoardSlotDefinition(int moveAmount, int weight)
            : base(
                weight,
                moveAmount < 0
                    ? new Color(1f, 0.35f, 0.25f)
                    : new Color(0.25f, 0.9f, 0.35f),
                moveAmount < 0
                    ? $"뒤로 {Mathf.Abs(moveAmount)}칸 이동합니다."
                    : $"앞으로 {moveAmount}칸 이동합니다.")
        {
            this.moveAmount = moveAmount;
        }

        public override void Resolve(in BoardSlotContext context)
        {
            if (!context.Movement.TryMoveBy(
                    context.PlayerId,
                    moveAmount,
                    movementType,
                    out PlayerMovementData movement))
            {
                return;
            }

            movement.TriggerBoardSlot = triggerDestinationSlot;
            context.Output.AddMovement(movement);
        }
    }

    public readonly struct BoardSlotContext
    {
        public int PlayerId { get; }
        public IPlayerMovementService Movement { get; }
        public ICardService Cards { get; }
        public NetworkPlayerRegistry Players { get; }
        public GameplayResolutionOutput Output { get; }

        public BoardSlotContext(
            int playerId,
            IPlayerMovementService movement,
            ICardService cards,
            NetworkPlayerRegistry players,
            GameplayResolutionOutput output)
        {
            PlayerId = playerId;
            Movement = movement;
            Cards = cards;
            Players = players;
            Output = output;
        }
    }
}
