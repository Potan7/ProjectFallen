using System;
using System.Collections;
using System.Reflection;
using LitMotion;
using Runtime.Game.Card;
using Runtime.Game.UI.Common;
using Runtime.Game.UI.GamePlay;
using Runtime.Game.UI.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;

// Unity CLI: command script run --file Tools/Tests/CardInspectionSmoke.cs --entry CardInspectionSmoke.Run
public static class CardInspectionSmoke
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Run()
    {
        if (Application.isPlaying) throw new Exception("Run in Edit Mode.");
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/GameScene.unity");
        try
        {
            GameUIView ui = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<GameUIView>(true) is GameUIView found) ui = found;
            if (ui == null) throw new Exception("Game UI is missing.");
            var detail = (CardDetailView)Field(ui, "cardDetailView");
            var log = ui.GameLogWindow;
            log.ConfigureMiniCardLog(ui.CardUseWindow.CardViewPrefab, detail.ShowWithContext, detail.Hide);
            ui.CardUseWindow.SetDetailCallbacks(detail.Show, detail.Hide);
            var card = new CardData { namespaceId = "check:card", cardName = "확대 확인", cardDescription = "카드 설명", targetSelector = new SelectedPlayerTargetSelector() };
            var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Right };

            ui.CardUseWindow.Show(1, 1, 0, card, false, default, true, false, false, null, false, null, null);
            var presented = ((IList)Field(ui.CardUseWindow, "_cards"))[0];
            var view = (UICardView)presented.GetType().GetField("View").GetValue(presented);
            view.OnPointerClick(pointer);
            Check(view.IsDetailOpen && ((CanvasGroup)Field(detail, "panel")).alpha == 1f, "Presented card right click");
            view.OnPointerClick(pointer);
            Check(!view.IsDetailOpen, "Presented card close");
            view.SetFaceDown(true);
            view.OnPointerClick(pointer);
            Check(!view.IsDetailOpen, "Concealed card protection");

            ui.AppendMainCardLog(card, new CardUseAnnouncement(1, 1, 0, card.namespaceId, false,
                false, new CardUseSelection(1), false, 1, 0, card.namespaceId, false,
                new CardUseSelection(1), false, 0f));
            var caster = new GameObject("Caster check", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var target = new GameObject("Target check", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            caster.transform.SetParent(log.transform, false);
            target.transform.SetParent(log.transform, false);
            caster.color = Color.red;
            target.color = Color.cyan;
            for (int i = 1; i < 5; i++) log.AppendCardLog(card, "사용: P1 → 대상: P2", caster, target);
            caster.color = Color.green;
            Invoke(log, "HandleSlotPointerEnter", 4);
            Check(((RectTransform)Field(log, "hoverParticipants")).gameObject.activeInHierarchy, "Participant strip is visible");
            Check(((Image)Field(log, "hoverCasterImage")).color == Color.red && ((Image)Field(log, "hoverTargetImage")).color == Color.cyan, "Portrait colors are captured per entry");
            Check(!((Image)Field(log, "hoverCasterImage")).raycastTarget && !((Image)Field(log, "hoverTargetImage")).raycastTarget, "Portraits do not block card interaction");
            Invoke(log, "HandleSlotPointerExit", 4);
            var slots = (IList)Field(log, "_miniCardSlots");
            for (int i = 0; i < 5; i++)
                Check(((TextMeshProUGUI)Field(slots[i], "_latestLabel")).gameObject.activeSelf == (i == 4), "Only newest card is marked");
            Invoke(log, "HandleSlotPointerEnter", 0);
            var preview = (UICardView)Field(log, "_hoverPreviewCard");
            Check(preview.gameObject.activeSelf, "Log hover");
            Check(!((RectTransform)Field(log, "hoverParticipants")).gameObject.activeSelf, "Missing profiles hide the strip");
            Check(((TextMeshProUGUI)Field(preview, "cardDescription")).text == card.cardDescription, "Hover card keeps its original description");
            Invoke(log, "HandleSlotRightClick", 0);
            Check(((CanvasGroup)Field(detail, "panel")).alpha == 1f, "Log right click");
            Check(((TextMeshProUGUI)Field(detail, "cardDescriptionText")).text.Contains("사용: P1 → 대상: P2"), "Detail shows caster and target");
            log.AppendCardLog(new CardData { namespaceId = "check:new", cardName = "새 카드" });
            Check((int)Field(log, "_detailOpenSlotIndex") == -1 && ((CanvasGroup)Field(detail, "panel")).alpha == 0f, "Rollover closes old detail");
            Check(((IList)Field(log, "_miniCardLogs")).Count == 5, "Five image limit");
            log.AppendCardLog(new CardData { namespaceId = "concealed" });
            Check(((IList)Field(log, "_miniCardLogs")).Count == 5, "Concealed log protection");

            using var local = new LocalPlayerContext(null, null);
            ((R3.ReactiveProperty<int>)Field(local, "_activePlayerId")).Value = 0;
            typeof(GameUIView).GetField("_localPlayerContext", Private).SetValue(ui, local);
            var profiles = (PlayerProfileContainerView)Field(ui, "playerProfiles");
            var profileMap = (IDictionary)Field(profiles, "_playerProfiles");
            foreach (var pair in new[] { (0, caster), (1, target) })
            {
                var profile = new GameObject("Profile check", typeof(RectTransform), typeof(PlayerProfileView)).GetComponent<PlayerProfileView>();
                profile.transform.SetParent(log.transform, false);
                typeof(PlayerProfileView).GetField("playerProfileImage", Private).SetValue(profile, pair.Item2);
                profileMap.Add(pair.Item1, profile);
            }

            var selfCard = new CardData { namespaceId = "check:self", cardName = "자체 효과", targetSelector = new SelfTargetSelector() };
            ui.AppendMainCardLog(selfCard, Announcement(selfCard, 0, 0));
            Invoke(log, "HandleSlotPointerEnter", 4);
            Check(((RectTransform)Field(log, "hoverParticipants")).gameObject.activeSelf, "Untargeted card shows caster");
            Check(!((Image)Field(log, "hoverTargetImage")).gameObject.activeSelf && !((GameObject)Field(log, "hoverTargetArrow")).activeSelf, "Untargeted card hides target and arrow");
            Check(((Image)Field(log, "hoverCasterImage")).rectTransform.anchoredPosition.x == 0f, "Lone caster is centered");
            Invoke(log, "HandleSlotPointerExit", 4);

            // 카드 데이터를 이미 알고 있는 클라이언트에서도 타인의 비밀 로그는 안전한 대체 데이터만 남깁니다.
            ui.AppendMainCardLog(card, Announcement(card, 1, 0, true));
            var secretEntry = ((IList)Field(log, "_miniCardLogs"))[4];
            Check((CardData)PublicField(secretEntry, "Card") != card && (bool)PublicField(secretEntry, "IsConcealed"), "Other player's secret identity is discarded");
            Check(!(bool)PublicField(secretEntry, "HasTarget") && !((string)PublicField(secretEntry, "UsageSummary")).Contains("대상"), "Secret target is not retained");
            Invoke(log, "HandleSlotPointerEnter", 4);
            Check((bool)Field(preview, "_isFaceDown"), "Other player's secret hover uses card back");
            Check(!((Image)Field(log, "hoverTargetImage")).gameObject.activeSelf, "Secret hover only shows caster");
            Check(((TextMeshProUGUI)Field(slots[4], "_fallbackText")).text == "비밀 카드 시전", "Secret use is listed in main history");
            Invoke(log, "HandleSlotRightClick", 4);
            Check(((TextMeshProUGUI)Field(detail, "cardNameText")).text == "비밀 카드 시전" && !((TextMeshProUGUI)Field(detail, "cardDescriptionText")).text.Contains(card.cardDescription), "Right click cannot reveal secret content");
            Invoke(log, "HandleSlotPointerExit", 4);

            ui.AppendMainCardLog(null, Announcement(card, 1, 0, true, false));
            Check((bool)PublicField(((IList)Field(log, "_miniCardLogs"))[4], "IsConcealed"), "Redacted network announcement is logged");
            ui.AppendMainCardLog(card, Announcement(card, 0, 1, true));
            var ownEntry = ((IList)Field(log, "_miniCardLogs"))[4];
            Check((CardData)PublicField(ownEntry, "Card") == card && !(bool)PublicField(ownEntry, "IsConcealed"), "Own secret remains inspectable");
            Invoke(log, "HandleSlotPointerEnter", 4);
            Check(!(bool)Field(preview, "_isFaceDown") && ((Image)Field(log, "hoverTargetImage")).gameObject.activeSelf, "Own secret hover shows permitted content and target");
            Invoke(log, "HandleSlotPointerExit", 4);
            detail.Show(card);
            Check(!((TextMeshProUGUI)Field(detail, "cardDescriptionText")).text.Contains("사용:"), "Hand details do not inherit log context");
            Invoke(log, "OnDisable");
            Invoke(ui.CardUseWindow, "ReleaseAllCards");
            Debug.Log("Card inspection smoke: passed.");
            return "PASS: caster-only hover, secret-use history, redacted data, own-secret inspection, newest marker and rollover.";
        }
        finally
        {
            // Edit Mode에서는 OnDestroy가 생략되므로 미리보기 애니메이션을 직접 정리합니다.
            foreach (var root in scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (component != null)
                        foreach (var field in component.GetType().GetFields(Private))
                            if (field.FieldType == typeof(LitMotion.MotionHandle))
                                ((LitMotion.MotionHandle)field.GetValue(component)).TryCancel();
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static object Field(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    private static object PublicField(object target, string name) => target.GetType().GetField(name).GetValue(target);
    private static CardUseAnnouncement Announcement(CardData card, int caster, int target, bool secret = false, bool identityVisible = true) =>
        new(1, 1, caster, identityVisible ? card.namespaceId : null, secret, false, new CardUseSelection(target), false,
            1, caster, identityVisible ? card.namespaceId : null, secret, new CardUseSelection(target), false, 0f);
    private static void Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
