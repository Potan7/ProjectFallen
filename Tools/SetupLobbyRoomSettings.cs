using System;
using Runtime.Lobby.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Unity CLI: command script run Tools/SetupLobbyRoomSettings.cs (Edit Mode).
public static class SetupLobbyRoomSettings
{
    private static TMP_FontAsset _font;
    private static readonly Color Ink = new(.94f,.96f,1);
    private static readonly Color Muted = new(.62f,.71f,.82f);
    private static readonly Color Accent = new(.28f,.65f,.8f);
    private static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go=new GameObject(name,typeof(RectTransform)); go.layer=5;
        var r=(RectTransform)go.transform; r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=Vector2.one*.5f; r.anchoredPosition=pos; r.sizeDelta=size; return r;
    }
    private static Image Image(RectTransform r, Color color)
    { var image=r.gameObject.AddComponent<Image>(); image.color=color; return image; }
    private static TMP_Text Text(string name, Transform parent, string value, Vector2 pos, Vector2 size, float fontSize=22)
    {
        var t=Rect(name,parent,pos,size).gameObject.AddComponent<TextMeshProUGUI>();
        t.font=_font; t.text=value; t.color=Ink; t.fontSize=fontSize;
        t.alignment=TextAlignmentOptions.MidlineLeft; t.raycastTarget=false; return t;
    }
    private static Button Button(string name,Transform parent,string value,Vector2 pos,Vector2 size,bool accent=false)
    {
        var r=Rect(name,parent,pos,size); var image=Image(r,accent?new Color(.14f,.37f,.48f):new Color(.14f,.2f,.28f));
        var b=r.gameObject.AddComponent<Button>(); b.targetGraphic=image;
        Text("Label",r,value,Vector2.zero,size,22).alignment=TextAlignmentOptions.Center; return b;
    }
    private static Toggle Toggle(string name,Transform parent,string value,Vector2 pos,float width)
    {
        var r=Rect(name,parent,pos,new Vector2(width,50));
        var bg=Rect("Checkbox",r,new Vector2(-width/2+19,0),new Vector2(30,30)); var image=Image(bg,new Color(.22f,.29f,.38f));
        var check=Image(Rect("Check",bg,Vector2.zero,new Vector2(18,18)),Accent);
        var toggle=r.gameObject.AddComponent<Toggle>(); toggle.targetGraphic=image; toggle.graphic=check;
        toggle.isOn=true;
        Text("Label",r,value,new Vector2(25,0),new Vector2(width-60,48),22); return toggle;
    }
    private static Slider Slider(string name,Transform parent,float y,int min,int max,int value)
    {
        var r=Rect(name,parent,new Vector2(0,y),new Vector2(540,40));
        Image(Rect("Track",r,Vector2.zero,new Vector2(540,8)),new Color(.21f,.28f,.36f));
        var area=Rect("HandleArea",r,Vector2.zero,new Vector2(516,40));
        var handle=Rect("Handle",area,Vector2.zero,new Vector2(24,-6)); var image=Image(handle,Accent);
        var slider=r.gameObject.AddComponent<Slider>(); slider.handleRect=handle; slider.targetGraphic=image;
        slider.minValue=min; slider.maxValue=max; slider.wholeNumbers=true; slider.value=value; return slider;
    }
    private static ScrollRect Scroll(string name,Transform parent,Vector2 pos,Vector2 size)
    {
        var r=Rect(name,parent,pos,size); Image(r,new Color(.035f,.055f,.09f));
        var view=Rect("Viewport",r,Vector2.zero,Vector2.zero); view.anchorMin=Vector2.zero; view.anchorMax=Vector2.one;
        view.gameObject.AddComponent<RectMask2D>();
        var content=Rect("Content",view,Vector2.zero,Vector2.zero); content.anchorMin=new Vector2(0,1); content.anchorMax=Vector2.one; content.pivot=new Vector2(.5f,1);
        var layout=content.gameObject.AddComponent<VerticalLayoutGroup>(); layout.padding=new RectOffset(8,8,8,8); layout.spacing=8;
        layout.childControlWidth=layout.childControlHeight=true; layout.childForceExpandWidth=true; layout.childForceExpandHeight=false;
        var fitter=content.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        var scroll=r.gameObject.AddComponent<ScrollRect>(); scroll.viewport=view; scroll.content=content; scroll.horizontal=false; scroll.scrollSensitivity=40;
        return scroll;
    }
    private static TMP_InputField Search(Transform parent)
    {
        var r=Rect("CardSearch",parent,new Vector2(55,185),new Vector2(590,46)); var image=Image(r,new Color(.13f,.19f,.27f));
        var area=Rect("TextArea",r,Vector2.zero,new Vector2(560,40)); area.gameObject.AddComponent<RectMask2D>();
        var text=(TextMeshProUGUI)Text("Text",area,"",Vector2.zero,new Vector2(550,40),20);
        var placeholder=Text("Placeholder",area,"카드 이름 · 설명 · ID 검색",Vector2.zero,new Vector2(550,40),20); placeholder.color=Muted;
        var field=r.gameObject.AddComponent<TMP_InputField>(); field.textViewport=area; field.textComponent=text; field.placeholder=placeholder; field.targetGraphic=image;
        return field;
    }
    private static LobbyCardSettingRow CreateRow(Transform canvas)
    {
        var r=Rect("LobbyCardSettingRow",canvas,Vector2.zero,new Vector2(700,112));
        Image(r,new Color(.09f,.13f,.19f));
        var layout=r.gameObject.AddComponent<LayoutElement>(); layout.preferredHeight=112;
        var toggle=Toggle("Enabled",r,"",Vector2.zero,60); var tr=(RectTransform)toggle.transform;
        tr.anchorMin=tr.anchorMax=new Vector2(0,.5f); tr.anchoredPosition=new Vector2(32,0);
        var title=Text("Title",r,"카드 이름",Vector2.zero,Vector2.zero,23); var titleRect=title.rectTransform;
        titleRect.anchorMin=new Vector2(0,.55f); titleRect.anchorMax=new Vector2(1,1); titleRect.offsetMin=new Vector2(68,-4); titleRect.offsetMax=new Vector2(-80,-8);
        var desc=Text("Description",r,"설명",Vector2.zero,Vector2.zero,18); desc.color=Muted; desc.enableAutoSizing=true; desc.fontSizeMin=13; desc.fontSizeMax=18;
        var dr=desc.rectTransform; dr.anchorMin=Vector2.zero; dr.anchorMax=new Vector2(1,.6f); dr.offsetMin=new Vector2(68,8); dr.offsetMax=new Vector2(-14,-4);
        var details=Button("Details",r,"세부",Vector2.zero,new Vector2(62,40)); var br=(RectTransform)details.transform;
        br.anchorMin=br.anchorMax=new Vector2(1,.75f); br.anchoredPosition=new Vector2(-40,0);
        var component=r.gameObject.AddComponent<LobbyCardSettingRow>(); var data=new SerializedObject(component);
        data.FindProperty("enabledToggle").objectReferenceValue=toggle; data.FindProperty("titleText").objectReferenceValue=title;
        data.FindProperty("descriptionText").objectReferenceValue=desc; data.FindProperty("detailsButton").objectReferenceValue=details; data.ApplyModifiedPropertiesWithoutUndo();
        var prefab=PrefabUtility.SaveAsPrefabAsset(r.gameObject,"Assets/Prefabs/UI/LobbyCardSettingRow.prefab");
        UnityEngine.Object.DestroyImmediate(r.gameObject); return prefab.GetComponent<LobbyCardSettingRow>();
    }
    public static string Run()
    {
        if(Application.isPlaying) throw new Exception("Exit Play Mode first.");
        const string path="Assets/Scenes/LobbyScene.unity";
        var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        if(!scene.isLoaded) scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        if(scene.isDirty) throw new Exception("Save LobbyScene before setup.");
        LobbyUIManager manager=null;
        foreach(var root in scene.GetRootGameObjects()) { manager=root.GetComponentInChildren<LobbyUIManager>(true); if(manager!=null) break; }
        if(manager==null) throw new Exception("LobbyUIManager is missing.");
        var data=new SerializedObject(manager);
        var encyclopedia=(Button)data.FindProperty("encyclopediaButton").objectReferenceValue;
        var canvas=encyclopedia.transform.parent; _font=encyclopedia.GetComponentInChildren<TMP_Text>().font;
        var row=CreateRow(canvas);
        var screen=(LobbyRoomSettingScreen)data.FindProperty("roomSettingsScreen").objectReferenceValue;
        var controller=screen!=null?(RectTransform)screen.transform:Rect("RoomSettingsController",canvas,Vector2.zero,Vector2.zero);
        if(screen==null) screen=controller.gameObject.AddComponent<LobbyRoomSettingScreen>();
        foreach(var root in scene.GetRootGameObjects())
            foreach(var unused in root.GetComponentsInChildren<LobbyRoomSettingScreen>(true))
                if(unused!=screen && new SerializedObject(unused).FindProperty("window").objectReferenceValue==null)
                    UnityEngine.Object.DestroyImmediate(unused);
        controller.anchorMin=Vector2.zero; controller.anchorMax=Vector2.one;
        // 이 도구가 만든 설정창만 교체하고 기존 로비 UI는 유지합니다.
        var old=controller.Find("RoomSettingsWindow"); if(old!=null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        var overlay=Rect("RoomSettingsWindow",controller,Vector2.zero,Vector2.zero); overlay.anchorMin=Vector2.zero; overlay.anchorMax=Vector2.one;
        Image(overlay,new Color(.015f,.025f,.045f,.88f));
        var panel=Rect("Panel",overlay,Vector2.zero,new Vector2(1460,930)); Image(panel,new Color(.055f,.08f,.125f));
        Image(Rect("Accent",panel,new Vector2(0,462),new Vector2(1460,6)),Accent);
        Text("Title",panel,"방 세부 설정",new Vector2(-420,395),new Vector2(480,60),36);
        Text("Subtitle",panel,"게임 규칙부터 카드 한 장까지, 이 방의 플레이를 직접 정하세요.",new Vector2(0,345),new Vector2(1320,36),21).color=Muted;
        var rulesTab=Button("RulesTab",panel,"게임 규칙",new Vector2(-510,285),new Vector2(300,54),true);
        var cardsTab=Button("CardsTab",panel,"카드팩 · 개별 카드",new Vector2(-180,285),new Vector2(330,54));
        var rules=Rect("Rules",panel,new Vector2(0,-30),new Vector2(1300,530));
        var left=Rect("Left",rules,new Vector2(-330,0),new Vector2(580,530));
        var right=Rect("Right",rules,new Vector2(330,0),new Vector2(580,530));
        string[] labels={"카드 응답 시간","턴 시작 선택지","턴당 드로우 개수","맵 길이","와일드 타일 수"};
        string[] hints={"5~120초 · 카운터 등 다른 플레이어의 응답 대기","2~5장 · 후보가 부족하면 남은 카드만 제시","0~5장 · 선택 방식에서는 선택을 개수만큼 반복","16~160칸 · 정사각형 보드에 맞춰 4칸 단위","0~12개 · 출발과 결승 사이에 고르게 배치"};
        int[] mins={1,2,0,4,0}, maxs={24,5,5,40,12}, defaults={6,3,1,13,3};
        var sliders=new Slider[5]; var values=new TMP_Text[5];
        for(int i=0;i<5;i++)
        {
            var parent=i<3?left:right;
            float y=i==0||i==3?185:i==2||i==4?25:-135;
            Text("Label"+i,parent,labels[i],new Vector2(-130,y),new Vector2(280,40),25);
            values[i]=Text("Value"+i,parent,"",new Vector2(150,y),new Vector2(240,40),23); values[i].alignment=TextAlignmentOptions.MidlineRight;
            sliders[i]=Slider("Rule"+i,parent,y-48,mins[i],maxs[i],defaults[i]);
            Text("Hint"+i,parent,hints[i],new Vector2(0,y-91),new Vector2(540,40),17).color=Muted;
        }
        var useDraft=Toggle("UseDraft",right,"드로우 시 카드 선택 사용",new Vector2(0,-135),540);
        Text("ModeHint",right,"켜짐: 후보 중 1장 선택 / 꺼짐: 무작위 직접 지급",new Vector2(0,-190),new Vector2(540,48),18).color=Muted;
        var cards=Rect("Cards",panel,new Vector2(0,-20),new Vector2(1340,540));
        Text("PacksTitle",cards,"설치된 카드팩",new Vector2(-500,235),new Vector2(300,40),25);
        var selected=Text("SelectedPack",cards,"카드별 허용 설정",new Vector2(130,235),new Vector2(940,40),25);
        var packScroll=Scroll("PackScroll",cards,new Vector2(-500,-10),new Vector2(300,430));
        var cardScroll=Scroll("CardScroll",cards,new Vector2(165,-65),new Vector2(970,350));
        var search=Search(cards);
        var allow=Button("AllowAll",cards,"모두 허용",new Vector2(430,185),new Vector2(135,46));
        var exclude=Button("ExcludeAll",cards,"모두 제외",new Vector2(580,185),new Vector2(135,46));
        string[] categories={"전체","일반","함정","카운터","와일드"}; var filters=new Button[5];
        for(int i=0;i<5;i++) filters[i]=Button("Category"+i,cards,categories[i],new Vector2(-240+i*195,125),new Vector2(180,42));
        var catalogStatus=Text("CatalogStatus",cards,"카드팩을 불러오는 중…",new Vector2(0,-270),new Vector2(1300,36),19); catalogStatus.color=Muted;
        var status=Text("Status",panel,"적용하면 모든 플레이어의 준비가 해제됩니다.",new Vector2(0,-350),new Vector2(1320,62),20); status.color=new Color(.94f,.76f,.43f);
        var defaultsButton=Button("Defaults",panel,"전체 기본값",new Vector2(-520,-415),new Vector2(250,58));
        var close=Button("Close",panel,"취소 / 닫기",new Vector2(270,-415),new Vector2(230,58));
        var apply=Button("Apply",panel,"설정 적용",new Vector2(530,-415),new Vector2(230,58),true);
        var settings=new SerializedObject(screen);
        string[] names={"window","rulesPanel","cardsPanel","rulesTab","cardsTab","useDraftToggle","statusText","catalogStatusText","selectedPackText","cardSearch","allowAllButton","excludeAllButton","packScroll","cardScroll","rowPrefab","applyButton","defaultsButton","closeButton"};
        UnityEngine.Object[] objects={overlay.gameObject,rules.gameObject,cards.gameObject,rulesTab,cardsTab,useDraft,status,catalogStatus,selected,search,allow,exclude,packScroll,cardScroll,row,apply,defaultsButton,close};
        for(int i=0;i<names.Length;i++) settings.FindProperty(names[i]).objectReferenceValue=objects[i];
        foreach(string name in new[]{"ruleSliders","ruleValueTexts","categoryButtons"})
        {
            var array=settings.FindProperty(name); array.arraySize=5;
            for(int i=0;i<5;i++) array.GetArrayElementAtIndex(i).objectReferenceValue=name=="ruleSliders"?(UnityEngine.Object)sliders[i]:name=="ruleValueTexts"?values[i]:filters[i];
        }
        settings.ApplyModifiedPropertiesWithoutUndo();
        cards.gameObject.SetActive(false); overlay.gameObject.SetActive(false);
        data.FindProperty("roomSettingsScreen").objectReferenceValue=screen; data.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        return "Detailed room settings tabs, pack/card lists, search, filters, rule controls and row prefab are configured.";
    }
}
