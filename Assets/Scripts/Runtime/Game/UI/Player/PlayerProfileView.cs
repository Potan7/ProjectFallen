using UnityEngine;
using UnityEngine.EventSystems;

namespace Runtime.Game.UI.Player
{
    public class PlayerProfileView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private int _playerId;
        
        public void Initialize(int playerId)
        {
            _playerId = playerId;
        }
        
        public void OnPointerDown(PointerEventData eventData)
        {
            throw new System.NotImplementedException();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            throw new System.NotImplementedException();
        }
    }
}