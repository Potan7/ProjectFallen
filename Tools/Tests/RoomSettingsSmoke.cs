using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Lobby;
using Runtime.Lobby.UI;
using Runtime.Shared;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Unity CLI: command script run Tools/Tests/RoomSettingsSmoke.cs (Edit Mode, LobbyScene open).
public static class RoomSettingsSmoke
{
    private static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static void SetRules(NetworkSession session,RoomSettings rules) => typeof(NetworkSession).GetProperty("RoomSettings").GetSetMethod(true).Invoke(session,new object[]{rules});
    private static void Assert(bool condition,string message) { if(!condition) throw new Exception(message); }
    private static object Call(object target,string name,params object[] args) => target.GetType().GetMethod(name,Private).Invoke(target,args);
    private static void Capture(Camera camera,RenderTexture target,string name)
    {
        Canvas.ForceUpdateCanvases(); camera.Render(); var previous=RenderTexture.active; RenderTexture.active=target;
        var image=new Texture2D(1920,1080,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,1920,1080),0,0); image.Apply();
        System.IO.Directory.CreateDirectory("Temp/LobbySettings"); System.IO.File.WriteAllBytes("Temp/LobbySettings/"+name+".png",image.EncodeToPNG());
        RenderTexture.active=previous; UnityEngine.Object.DestroyImmediate(image);
    }
    public static string Run()
    {
        if(Application.isPlaying) throw new Exception("Use Edit Mode.");
        using var catalog=new CardCatalogService(); catalog.StartAsync().GetAwaiter().GetResult();
        Assert(catalog.IsValid,"Catalog failed to load.");
        var defaults=RoomSettings.Default;
        Assert(defaults.ValidateCatalog(catalog.Cards,out _),"Invalid catalog defaults.");
        foreach(int count in new[]{-1,6}) { var bad=defaults; bad.TurnDrawCount=count; Assert(!bad.IsValid,"Invalid draw count accepted."); }
        foreach(int length in new[]{0,15,17,161,164}) { var bad=defaults; bad.MapLength=length; Assert(!bad.IsValid,"Invalid map length accepted."); }
        foreach(int length in new[]{16,52,80,160}) { var good=defaults; good.MapLength=length; Assert(good.IsValid,"Valid map length rejected."); }
        var allDisabled=defaults; allDisabled.DisabledPacks=catalog.Packs.Select(p=>p.DataPackName).ToArray();
        Assert(!allDisabled.ValidateCatalog(catalog.Cards,out _),"Empty pools accepted.");
        var unknown=defaults; unknown.DisabledCards=new[]{"missing:card"}; Assert(!unknown.ValidateCatalog(catalog.Cards,out _),"Unknown card accepted.");
        var session=new NetworkSession();
        var chosen=defaults; chosen.MapLength=80; chosen.WildTileCount=5; chosen.TurnDrawCount=2; chosen.CardResponseSeconds=45;
        chosen.DisabledCards=new[]{catalog.Cards.First(c=>c.pools.Contains(CardPoolIds.EffectDraw)).namespaceId};
        var copied=chosen.Copy(); chosen.DisabledCards[0]="missing:changed";
        Assert(copied.DisabledCards[0]!="missing:changed","Snapshot arrays were shared."); chosen=copied;
        Assert(chosen.ValidateCatalog(catalog.Cards,out _),"Single-card exclusion invalid.");
        SetRules(session,chosen);
        using(var game=new GameSessionSettings(2,chosen.CardResponseSeconds,session:session))
            Assert(game.TurnDrawCount==2&&game.UseTurnDraft&&game.CardResponseTimeout.TotalSeconds==45,"Rules did not reach game settings.");
        var cards=new CardService(new Database(catalog.Cards),session);
        foreach(string pool in new[]{CardPoolIds.TurnDraft,CardPoolIds.EffectDraw,CardPoolIds.WildOnly})
        {
            var batch=new List<string>(); Assert(cards.TryDrawCards(pool,1000,batch),"Enabled draw pool unexpectedly empty.");
            Assert(batch.Count==batch.Distinct().Count()&&batch.All(chosen.IsCardEnabled),"Excluded or duplicate card drawn.");
            for(int i=0;i<60;i++) Assert(cards.TryDrawCard(pool,out string id)&&chosen.IsCardEnabled(id),"Excluded single card drawn.");
        }
        var blocked=defaults; blocked.DisabledPacks=catalog.Packs.Select(p=>p.DataPackName).ToArray(); SetRules(session,blocked);
        Assert(!cards.TryDrawCard(CardPoolIds.EffectDraw,out _),"Disabled pack drew a card.");
        var extension=new CardData { namespaceId="expansion:sample", pools=new List<string>{CardPoolIds.EffectDraw,CardPoolIds.TurnDraft} };
        var mixed=catalog.Cards.Concat(new[]{extension}).ToArray();
        var mixedService=new CardService(new Database(mixed),session);
        Assert(mixedService.TryDrawCard(CardPoolIds.EffectDraw,out string extensionId)&&extensionId==extension.namespaceId,"Disabling one pack also disabled other packs.");
        SetRules(session,chosen);
        var map=AssetDatabase.LoadAssetAtPath<BoardMapSettings>("Assets/ScriptableObjects/DefaultBoardMapSettings.asset");
        foreach(int length in new[]{16,52,80,160})
        {
            var rules=chosen; rules.MapLength=length; SetRules(session,rules);
            var replicaSession=new NetworkSession(); SetRules(replicaSession,rules.Copy());
            var board=new BoardService(map,session); var replica=new BoardService(map,replicaSession); board.Initialize(817); replica.Initialize(817);
            Assert(board.TrackLength==length&&board.HasReachedGoal(length-1)&&!board.HasReachedGoal(length-2),"Map length or goal mismatch.");
            int wild=0; for(int i=0;i<length;i++) { var slot=board.GetSlot(i); Assert(slot.GetType()==replica.GetSlot(i).GetType(),"Seed mismatch."); if(slot is DrawBoardSlotDefinition draw&&draw.IsWildDraw) wild++; }
            Assert(wild==5,"Wild tile count mismatch.");
        }
        var manager=UnityEngine.Object.FindFirstObjectByType<LobbyUIManager>(FindObjectsInactive.Include);
        var original=manager==null?null:(LobbyRoomSettingScreen)new SerializedObject(manager).FindProperty("roomSettingsScreen").objectReferenceValue;
        Assert(original!=null,"Open LobbyScene first.");
        var root=new GameObject("Room settings check"); var target=new RenderTexture(1920,1080,24);
        try
        {
            var networkObject=new GameObject("Offline settings authority",typeof(LobbyNetworkManager)); networkObject.transform.SetParent(root.transform);
            var network=networkObject.GetComponent<LobbyNetworkManager>();
            typeof(LobbyNetworkManager).GetField("_cardCatalogService",Private).SetValue(network,catalog);
            Assert(!network.ApplyRoomSettings(chosen),"Offline settings changed server rules.");
            var canvasObject=new GameObject("Preview canvas",typeof(RectTransform),typeof(Canvas)); canvasObject.layer=5; canvasObject.transform.SetParent(root.transform,false);
            var canvas=canvasObject.GetComponent<Canvas>(); canvas.renderMode=RenderMode.WorldSpace; ((RectTransform)canvas.transform).sizeDelta=new Vector2(1920,1080);
            var cameraObject=new GameObject("Preview camera",typeof(Camera)); cameraObject.transform.SetParent(root.transform,false); cameraObject.transform.position=new Vector3(0,0,-10);
            var camera=cameraObject.GetComponent<Camera>(); camera.orthographic=true; camera.orthographicSize=540; camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.09f,.13f,.18f); camera.cullingMask=1<<5; camera.targetTexture=target; canvas.worldCamera=camera;
            var screen=UnityEngine.Object.Instantiate(original,canvas.transform); screen.Initialize(network); screen.SendMessage("Awake"); screen.Open();
            var data=new SerializedObject(screen);
            var sliderArray=data.FindProperty("ruleSliders"); var sliders=new Slider[5]; for(int i=0;i<5;i++) sliders[i]=(Slider)sliderArray.GetArrayElementAtIndex(i).objectReferenceValue;
            var apply=(Button)data.FindProperty("applyButton").objectReferenceValue;
            Assert(!apply.gameObject.activeSelf&&sliders.All(s=>!s.interactable),"Non-host rules were editable.");
            ((Button)data.FindProperty("cardsTab").objectReferenceValue).onClick.Invoke();
            foreach(var row in screen.GetComponentsInChildren<LobbyCardSettingRow>()) row.SendMessage("Awake");
            var search=(TMP_InputField)data.FindProperty("cardSearch").objectReferenceValue; search.text="does-not-exist-817";
            var scroll=(ScrollRect)data.FindProperty("cardScroll").objectReferenceValue;
            Assert(scroll.content.GetComponentsInChildren<LobbyCardSettingRow>().Length==0,"Card search failed."); search.text="";
            Assert(scroll.content.GetComponentsInChildren<LobbyCardSettingRow>().Length>0,"Cards are missing.");
            typeof(LobbyRoomSettingScreen).GetField("_editable",Private).SetValue(screen,true); Call(screen,"RefreshRows");
            apply.gameObject.SetActive(true); var reset=(Button)data.FindProperty("defaultsButton").objectReferenceValue; reset.gameObject.SetActive(true);
            foreach(var slider in sliders) slider.interactable=true;
            var cardRow=scroll.content.GetComponentsInChildren<LobbyCardSettingRow>()[0]; var toggle=cardRow.GetComponentInChildren<Toggle>(); toggle.isOn=false;
            var draft=(RoomSettings)Call(screen,"ReadValues"); Assert(!draft.IsCardEnabled(cardRow.Key),"Card checkbox did not exclude card: " + cardRow.Key + " state=" + toggle.isOn + " active=" + toggle.isActiveAndEnabled + " excluded=" + string.Join(",", draft.DisabledCards));
            reset.onClick.Invoke(); draft=(RoomSettings)Call(screen,"ReadValues"); Assert(draft.IsCardEnabled(cardRow.Key)&&draft.MapLength==52,"Reset did not restore rules and cards.");
            var packScroll=(ScrollRect)data.FindProperty("packScroll").objectReferenceValue; var pack=packScroll.content.GetComponentInChildren<LobbyCardSettingRow>();
            pack.GetComponentInChildren<Toggle>().isOn=false; draft=(RoomSettings)Call(screen,"ReadValues"); Assert(!draft.IsCardEnabled(cardRow.Key),"Pack checkbox did not exclude pack.");
            pack.GetComponentInChildren<Toggle>().isOn=true;
            sliders[0].value=9; sliders[2].value=2; sliders[3].value=20; sliders[4].value=5;
            ((TMP_Text)data.FindProperty("statusText").objectReferenceValue).text="적용하면 전원의 준비가 해제됩니다. 닫으면 변경사항이 취소됩니다.";
            ((Button)data.FindProperty("rulesTab").objectReferenceValue).onClick.Invoke(); Capture(camera,target,"rules");
            ((Button)data.FindProperty("cardsTab").objectReferenceValue).onClick.Invoke(); toggle.isOn=false; Capture(camera,target,"cards");
            screen.Close(); screen.Open(); draft=(RoomSettings)Call(screen,"ReadValues"); Assert(draft.MapLength==52&&draft.DisabledCards.Length==0,"Cancel did not discard edits.");
            return "PASS: catalog validation, card/pack exclusion in all pools, draw rules, 4 map lengths and seeds, wild counts, read-only UI, card search, toggles, reset and cancel. Temp/LobbySettings/rules.png; cards.png";
        }
        finally { UnityEngine.Object.DestroyImmediate(root); target.Release(); UnityEngine.Object.DestroyImmediate(target); }
    }
    private sealed class Database:ICardDatabase
    {
        private readonly IReadOnlyList<CardData> _cards;
        public Database(IReadOnlyList<CardData> cards) { _cards=cards; }
        public bool IsCatalogValid=>true;
        public CardData GetCardData(string id)=>_cards.FirstOrDefault(c=>c.namespaceId==id);
        public bool TryGetCardData(string id,out CardData card) { card=GetCardData(id); return card!=null; }
        public bool TryGetNamespaceId(ulong id,out string name) { name=null; return false; }
        public bool TryGetNetworkCardId(string name,out ulong id) { id=0; return false; }
        public IReadOnlyList<CardData> GetCardAllCardsByType(CardType type)=>_cards.Where(c=>c.cardType==type).ToArray();
        public IReadOnlyList<CardData> GetCardsByPool(string pool)=>_cards.Where(c=>c.pools.Contains(pool)).ToArray();
    }
}
