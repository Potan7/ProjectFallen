
namespace Runtime.Game.Board
{
    public interface IBoardService
    {
        /// <summary>
        /// 라인의 길이
        /// </summary>
        int TrackLength { get; }

        bool IsInitialized { get; }

        void Initialize(int seed);

        BoardSlotDefinition GetSlot(int tileIndex);

        /// <summary>
        /// 현재 위치에서 주사위 결과만큼 이동한 새 위치 계산
        /// </summary>
        /// <param name="currentPosition"></param>
        /// <param name="diceRoll"></param>
        /// <returns></returns>
        int CalculateNextPosition(int currentPosition, int diceRoll);

        int CalculateMovedPosition(int currentPosition, int amount);

        /// <summary>
        /// 플레이어가 골인지점에 도착했는지 확인
        /// </summary>
        /// <param name="position"></param>
        /// <returns></returns>
        bool HasReachedGoal(int position);
    }
}
