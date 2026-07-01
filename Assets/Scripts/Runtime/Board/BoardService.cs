using UnityEngine;

namespace Runtime.Board
{
    public class BoardService : IBoardService
    {
        // 일단 임시로 길이 하드코딩
        public int TrackLength => 50;
        
        public int CalculateNextPosition(int currentPosition, int diceRoll)
        {
            int nextPosition = currentPosition + diceRoll;
            int goalIndex = TrackLength - 1;

            return Mathf.Min(nextPosition, goalIndex);
        }

        public bool HasReachedGoal(int position)
        {
            return position >= TrackLength - 1;
        }
    }
}