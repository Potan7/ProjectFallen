using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.MainMenu.Object
{
    public class NumberSelector : MonoBehaviour
    {
        [Header("Number Selector Configuration")]
        [SerializeField] private int minValue = 1;
        [SerializeField] private int maxValue = 10;
        [SerializeField] private int currentValue = 1;
        
        [Header("UI References")]
        [SerializeField] private TextMeshProUGUI valueDisplayText;
        [SerializeField] private Button incrementButton;
        [SerializeField] private Button decrementButton;

        public int CurrentValue => currentValue;

        private void Start()
        {
            UpdateText();
            
            incrementButton.onClick.AddListener(IncrementValue);
            decrementButton.onClick.AddListener(DecrementValue);
        }
        
        private void UpdateText()
        {
            valueDisplayText.SetText("{0}", currentValue);
            
            bool canIncrement = currentValue < maxValue;
            if (incrementButton.interactable != canIncrement)
                incrementButton.interactable = canIncrement;
            
            bool canDecrement = currentValue > minValue;
            if (decrementButton.interactable != canDecrement)
                decrementButton.interactable = canDecrement;
        }
        
        public void IncrementValue()
        {
            if (currentValue < maxValue)
            {
                currentValue++;
                UpdateText();
            }
        }
        
        public void DecrementValue()
        {
            if (currentValue > minValue)
            {
                currentValue--;
                UpdateText();
            }
        }
    }
}