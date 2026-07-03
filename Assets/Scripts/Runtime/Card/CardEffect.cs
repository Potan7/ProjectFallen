using Cysharp.Threading.Tasks;
using Runtime.Board;
using Runtime.GameFlow;
using Runtime.Network;
using UnityEngine;

namespace Runtime.Card
{
    /// <summary>
    /// 카드 효과가 실행될 때 비즈니스 서비스에 접근하기 위해 전달받는 런타임 컨텍스트입니다.
    /// </summary>
    public struct CardExecutionContext
    {
        public int OwnerPlayerId;
        public int TargetPlayerId;
        
        public IBoardService BoardService;
        public IGameFlowService GameFlowService;
        public ICardService CardService;
        public INetworkGameManager NetworkManagerRaw;
    }
}