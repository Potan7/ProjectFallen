using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using R3;
using Runtime.Game.UI.GamePlay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Unity CLI: command script run Tools/Tests/DiceRollButtonSmoke.cs (Play Mode).
public static class DiceRollButtonSmoke
{
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode first.");
        var view = UnityEngine.Object.FindFirstObjectByType<GameUIView>(FindObjectsInactive.Include);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var buttonField = typeof(GameUIView).GetField("rollDiceButton", flags);
        var playerField = typeof(GameUIView).GetField("_playerId", flags);
        var original = (Button)buttonField.GetValue(view);
        int player = (int)playerField.GetValue(view);
        var clone = UnityEngine.Object.Instantiate(original, original.transform.parent);
        buttonField.SetValue(view, clone);
        var feedback = clone.GetComponent<DiceRollButtonView>();
        var visuals = (RectTransform)typeof(DiceRollButtonView).GetField("visualRoot", flags).GetValue(feedback);
        var icon = (RectTransform)typeof(DiceRollButtonView).GetField("dieIcon", flags).GetValue(feedback);
        var glow = (CanvasGroup)typeof(DiceRollButtonView).GetField("glow", flags).GetValue(feedback);
        int clicks = 0;
        float timeScale = Time.timeScale;
        var selected = EventSystem.current.currentSelectedGameObject;
        using var subscription = view.OnRollDiceClicked.Subscribe(_ => clicks++);
        try
        {
            view.SetPlayerId(0);
            view.UpdateCurrentPlayer(1);
            if (clone.gameObject.activeSelf) throw new Exception("Button shown during another player's turn.");
            view.UpdateCurrentPlayer(0);
            Time.timeScale = 0f;
            await UniTask.Delay(250, ignoreTimeScale: true);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(clone.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            await UniTask.Delay(250, ignoreTimeScale: true);
            if (visuals.localScale.x < 1.03f || Mathf.DeltaAngle(0f, icon.localEulerAngles.z) > -14f || glow.alpha < 0.5f)
                throw new Exception("Hover animation did not respond while time was paused.");
            ExecuteEvents.Execute(clone.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            await UniTask.Delay(250, ignoreTimeScale: true);
            if (visuals.localScale.x > 0.97f) throw new Exception("Pressed feedback did not shrink the tray.");
            ExecuteEvents.Execute(clone.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(clone.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            if (clicks != 1) throw new Exception("Roll click must fire exactly once.");
            pointer.button = PointerEventData.InputButton.Right;
            ExecuteEvents.Execute(clone.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            if (clicks != 1) throw new Exception("Right click triggered a roll.");
            pointer.button = PointerEventData.InputButton.Left;
            clone.interactable = false;
            ExecuteEvents.Execute(clone.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            if (clicks != 1) throw new Exception("Disabled button triggered a roll.");
            view.DisableGameInput();
            if (clone.gameObject.activeSelf) throw new Exception("Unavailable button was not hidden.");
            view.UpdateCurrentPlayer(0);
            await UniTask.Delay(250, ignoreTimeScale: true);
            if (Mathf.Abs(visuals.localScale.x - 1f) > 0.01f || Mathf.Abs(Mathf.DeltaAngle(-8f, icon.localEulerAngles.z)) > 0.5f)
                throw new Exception("Re-enabled button retained its hover/pressed state.");
            var rect = (RectTransform)clone.transform;
            pointer.position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            if (hits.Count == 0 || hits[0].gameObject != clone.gameObject)
                throw new Exception("Tray visuals block the button's pointer hit area.");
            return "PASS: own-turn visibility, paused-time hover/press, single left click, right/disabled click rejection, hidden/re-enable reset and UI raycast.";
        }
        finally
        {
            Time.timeScale = timeScale;
            buttonField.SetValue(view, original);
            playerField.SetValue(view, player);
            EventSystem.current.SetSelectedGameObject(selected);
            UnityEngine.Object.Destroy(clone.gameObject);
        }
    }
}
