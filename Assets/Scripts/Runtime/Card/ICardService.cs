using System.Collections;
using System.Collections.Generic;

namespace Runtime.Card
{
    public interface ICardService
    {
        /// <summary>
        /// 랜덤한 카드를 뽑아 삽입
        /// </summary>
        /// <param name="playerId">넣을 플레이어 id</param>
        /// <param name="allowedTypes">뽑을 카테고리 풀 (null이면 전부)</param>
        /// <param name="count">뽑을 개수</param>
        void DrawCard(int playerId, IEnumerable<CardType> allowedTypes, int count);
        
        /// <summary>
        /// 랜덤한 카드 리스트를 draftValue에 넣어 반환 (골라 뽑기 용)
        /// </summary>
        /// <param name="draftValue"></param>
        /// <param name="allowedTypes"></param>
        /// <param name="counts"></param>
        void GenerateDraftOptions(IList<int> draftValue, IEnumerable<CardType> allowedTypes, int counts);

        /// <summary>
        /// 단일 카드 추가
        /// </summary>
        /// <param name="playerId"></param>
        /// <param name="cardId"></param>
        void AddCard(int playerId, int cardId);

        /// <summary>
        /// 카드 소유권 검증
        /// </summary>
        /// <param name="playerId"></param>
        /// <param name="cardId"></param>
        /// <returns></returns>
        bool ValidatePlayCard(int playerId, int cardId);

        /// <summary>
        /// 카드 사용하기
        /// </summary>
        /// <param name="playerId"></param>
        /// <param name="cardId"></param>
        void UseCard(int playerId, int cardId);

        /// <summary>
        /// 타겟에게서 카드를 가져오기
        /// </summary>
        /// <param name="stealerId"></param>
        /// <param name="victimId"></param>
        /// <param name="stolenCardId"></param>
        /// <returns></returns>
        bool StealCard(int stealerId, int victimId, out int stolenCardId);
        
        /// <summary>
        /// 특정 카드 버리기
        /// </summary>
        /// <param name="playerId"></param>
        /// <param name="cardId"></param>
        /// <returns></returns>
        bool DiscardCard(int playerId, int cardId);
        
        /// <summary>
        /// 플레이어 패 목록 조회
        /// </summary>
        /// <param name="playerId"></param>
        /// <returns></returns>
        IReadOnlyList<int> GetHand(int playerId);

    }
}