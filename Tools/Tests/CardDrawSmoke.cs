using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using R3;
using Runtime.Game.Card;
using Runtime.Game.UI.Common;
using Runtime.Game.UI.GamePlay;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

// Unity CLI: command script run Tools/Tests/CardDrawSmoke.cs (Play Mode).
public static class CardDrawSmoke
{
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode first.");
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var canvas = UnityEngine.Object.FindFirstObjectByType<GameUIView>().transform;
        var prefab = AssetDatabase.LoadAssetAtPath<UICardView>("Assets/Prefabs/Card.prefab");
        var host = new GameObject("Draw animation check", typeof(RectTransform));
        host.transform.SetParent(canvas, false);
        var draftObject = new GameObject("Draft check", typeof(RectTransform), typeof(DraftWindowView));
        draftObject.transform.SetParent(host.transform, false);
        var draft = draftObject.GetComponent<DraftWindowView>();
        var handObject = new GameObject("Hand check", typeof(RectTransform), typeof(HandCardContainerView));
        handObject.transform.SetParent(host.transform, false);
        ((RectTransform)handObject.transform).anchoredPosition = new Vector2(0f, -300f);
        var hand = handObject.GetComponent<HandCardContainerView>();
        foreach (var component in new MonoBehaviour[] { draft, hand })
        {
            component.GetType().GetField("cardViewPrefab", flags).SetValue(component, prefab);
            component.GetType().GetField("container", flags).SetValue(component, component.transform);
        }
        var cards = new[] {
            new CardData { namespaceId = "check:one", cardName = "전진", cardDescription = "앞으로 이동합니다." },
            new CardData { namespaceId = "check:two", cardName = "함정", cardDescription = "상대의 이동을 방해합니다." },
            new CardData { namespaceId = "check:three", cardName = "행운", cardDescription = "카드를 추가로 뽑습니다." } };
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        var viewsField = typeof(DraftWindowView).GetField("_activeViews", flags);
        var remaining = typeof(DraftWindowView).GetField("_remainingDeals", flags);
        var handViews = (List<UICardView>)typeof(HandCardContainerView).GetField("_cardViews", flags).GetValue(hand);
        var isDrawing = typeof(UICardView).GetField("_isDrawing", flags);
        float timeScale = Time.timeScale;
        int selected = -1;
        using var selection = draft.OnOptionClicked.Subscribe(index => selected = index);
        try
        {
            Time.timeScale = 0f;
            // CLI 스크립트 컴파일로 길어진 첫 프레임을 연출 시간에 포함하지 않습니다.
            await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
            draft.Show(cards);
            var views = (List<UICardView>)viewsField.GetValue(draft);
            if (views.Count != 3 || views[1].GetComponent<CanvasGroup>().alpha != 0f || views[2].GetComponent<CanvasGroup>().blocksRaycasts)
                throw new Exception("Draft cards must start in a staggered, non-interactive draw.");
            typeof(DraftWindowView).GetMethod("OnCardClicked", flags).Invoke(draft, new object[] { 1 });
            draft.CaptureSelection(0);
            if (selected != -1 || typeof(DraftWindowView).GetField("_selectedView", flags).GetValue(draft) != null)
                throw new Exception("Draft selection was accepted before all cards arrived.");
            await UniTask.Delay(220, ignoreTimeScale: true);
            if (!(bool)isDrawing.GetValue(views[0]))
                throw new Exception("The draw skipped straight to its final pose.");
            ScreenCapture.CaptureScreenshot("Temp/draft-draw-in-flight.png");
            await UniTask.DelayFrame(2);
            float dealDeadline = Time.realtimeSinceStartup + 2f;
            while ((int)remaining.GetValue(draft) > 0 && Time.realtimeSinceStartup < dealDeadline)
                await UniTask.Yield();
            if ((int)remaining.GetValue(draft) != 0)
                throw new Exception("Draft did not finish while game time was paused: remaining=" + remaining.GetValue(draft) +
                    "; poses=" + string.Join(",", views.ConvertAll(v => v.transform.localPosition + ":drawing=" + isDrawing.GetValue(v))));
            for (int i = 0; i < views.Count; i++)
            {
                var rect = (RectTransform)views[i].transform;
                if ((bool)isDrawing.GetValue(views[i]) || Vector2.Distance(rect.anchoredPosition, new Vector2((i - 1) * 220f, 0f)) > 0.01f ||
                    !views[i].GetComponent<CanvasGroup>().blocksRaycasts || Vector3.Distance(rect.localScale, Vector3.one) > 0.001f)
                    throw new Exception("Draft card failed to settle at its presented position.");
            }
            ScreenCapture.CaptureScreenshot("Temp/draft-draw-presented.png");
            await UniTask.DelayFrame(2);
            views[1].OnPointerClick(pointer);
            if (selected != 1) throw new Exception("Presented draft card could not be selected.");
            draft.CaptureSelection(1);
            draft.Hide(preserveSelection: true);
            var origin = draft.TakeDrawOrigin(cards[1].namespaceId);
            if (!origin.HasValue) throw new Exception("Selected draft card lost its handoff origin.");
            hand.Add(new HandCard(10, cards[1].namespaceId), cards[1], null, origin);
            if (Vector3.Distance(handViews[0].transform.position, origin.Value.Position) > 0.01f)
                throw new Exception("Draft-to-hand draw jumped away from the selected card.");
            for (int i = 0; i < 3; i++) hand.Add(new HandCard(20 + i, cards[i].namespaceId), cards[i], null);
            await UniTask.Delay(1100, ignoreTimeScale: true);
            foreach (var card in handViews)
            {
                var rect = (RectTransform)card.transform;
                var destination = (Vector2)typeof(UICardView).GetField("_layoutPosition", flags).GetValue(card);
                if ((bool)isDrawing.GetValue(card) || Vector2.Distance(rect.anchoredPosition, destination) > 0.01f || card.GetComponent<CanvasGroup>().alpha != 1f)
                    throw new Exception("Batched draws failed to follow the changing hand layout.");
            }
            Time.timeScale = timeScale;
            draft.Show(cards);
            await UniTask.Delay(50, ignoreTimeScale: true);
            draft.Hide();
            draft.Show(cards);
            await UniTask.Delay(1100, ignoreTimeScale: true);
            if ((int)remaining.GetValue(draft) != 0 || ((List<UICardView>)viewsField.GetValue(draft)).Count != 3)
                throw new Exception("Reopening during a deal left stale callbacks or cards.");
            draft.Hide();
            hand.Add(new HandCard(99, cards[0].namespaceId), cards[0], null);
            hand.ClearImmediate();
            await UniTask.Delay(800, ignoreTimeScale: true);
            if (handViews.Count != 0 || (float)typeof(HandCardContainerView).GetField("_nextDrawTime", flags).GetValue(hand) != 0f)
                throw new Exception("Clearing mid-draw did not cancel queued motion.");
            return "PASS: staggered draft presentation, selection lock/unlock, paused-time draws, selected-card handoff, batched hand layout, reopen and mid-draw cleanup.";
        }
        finally
        {
            Time.timeScale = timeScale;
            draft.Hide();
            hand.ClearImmediate();
            UnityEngine.Object.Destroy(host);
        }
    }
}
