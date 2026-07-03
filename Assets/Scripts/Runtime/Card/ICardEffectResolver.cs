using Cysharp.Threading.Tasks;

namespace Runtime.Card
{
    public interface ICardEffectResolver
    {
        /// <summary>
        /// 서버 권한으로 카드 효과 실행 흐름을 시작합니다.
        /// 내부적으로 효과 유닛들을 분석하여 스택에 예약하고, 인터럽트(카운터) 기회 대기 후 순차 실행합니다.
        /// </summary>
        UniTask PlayCardAsync(int ownerPlayerId, int targetPlayerId, CardData cardData);

        /// <summary>
        /// 상대방 효과 실행 중 끼어들기(카운터/반사 등) 카드를 대기 스택에 추가 적재할 때 호출됩니다.
        /// </summary>
        void PushInterruptCard(int interruptPlayerId, CardData interruptCardData);
    }
}
