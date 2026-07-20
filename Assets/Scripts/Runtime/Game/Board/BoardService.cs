using UnityEngine;

namespace Runtime.Game.Board
{
    public class BoardService : IBoardService
    {
        // 일단 임시로 길이 하드코딩
        public int TrackLength => 50;
        
        public int CalculateNextPosition(int currentPosition, int diceRoll)
        {
            return CalculateMovedPosition(currentPosition, diceRoll);
        }

        public int CalculateMovedPosition(int currentPosition, int amount)
        {
            return Mathf.Clamp(currentPosition + amount, 0, TrackLength - 1);
        }

        public bool HasReachedGoal(int position)
        {
            return position >= TrackLength - 1;
        }
    }
}
