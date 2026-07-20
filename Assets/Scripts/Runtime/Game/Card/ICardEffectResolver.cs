using Cysharp.Threading.Tasks;

namespace Runtime.Game.Card
{
    public interface ICardEffectResolver
    {
        bool CanPlayCard(int ownerPlayerId, in CardUseSelection selection, CardData cardData);

        /// <summary>
        /// 서버 권한으로 카드 효과 실행 흐름을 시작합니다.
        /// 카드의 조건을 확인한 뒤 대상 선택자와 사용 효과를 순차 실행합니다.
        /// </summary>
        UniTask<CardResolutionResult> PlayCardAsync(
            int ownerPlayerId,
            CardUseSelection selection,
            CardData cardData);

        /// <summary>
        /// 상대방 효과 실행 중 끼어들기(카운터/반사 등) 카드를 추가할 때 호출됩니다.
        /// </summary>
        void PushInterruptCard(int interruptPlayerId, CardData interruptCardData);
    }
}
