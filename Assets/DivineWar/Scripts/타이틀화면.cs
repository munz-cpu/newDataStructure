using System;
using System.Collections;
using System.Threading;
using Unity.Netcode;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Button = UnityEngine.UI.Button;
using Toggle = UnityEngine.UIElements.Toggle;

public sealed class 전장입장
{
    public static bool 서버빌드
    {
#if DIVINEWAR_DEDICATED
        get => true;
#else
        get => false;
#endif
    }

    public 참가연결 연결;
    public 왕직업 청록직업, 적색직업;
    public int 청록장착 = 왕직업목록.기본장착, 적색장착 = 왕직업목록.기본장착;
    public (왕직업 직업, int 장착)[] 참가직업들;
    public int 내팀;
    public string[] 닉네임들;
    public int[] 색들;
    public int AI팀마스크;
    public int 회관체력 = 전장규칙.기본회관체력, 보호시간;
    public 전장지도설정 지도설정;
    public static readonly Color32[] 진영색들 = { new(78, 212, 192, 255), new(255, 109, 103, 255), new(127, 175, 255, 255), new(255, 212, 113, 255), new(198, 151, 244, 255), new(153, 214, 100, 255) };
    public bool 디버그연습전;
    public static 전장입장 대기;

    public static 전장입장 가져오기()
    {
        var 정보 = 대기;
        대기 = null;
        return 정보;
    }
}

public sealed class 타이틀화면 : MonoBehaviour
{
    전장지도설정 로비지도 = 전장지도설정.기본;
    [SerializeField] Camera 타이틀카메라;
    [SerializeField] SpriteRenderer 타이틀문장;
    [SerializeField] CanvasGroup 메뉴카드;
    [SerializeField] Button 이전직업, 다음직업;
    [SerializeField] 스킬선택버튼[] 스킬칸버튼, 스킬후보버튼;
    [SerializeField] TMP_Text 장착설명;
    [SerializeField] Button 시작버튼, 디버그시작버튼, 방생성버튼, 참가버튼, 취소버튼, 멀티시작버튼;
    [SerializeField] TMP_Text 직업정보, 방상태, 버전표시;
    [SerializeField] TMP_InputField 참가코드;
    [SerializeField] NetworkManager 통신관리자;
    [SerializeField] AudioSource 배경음악재생기, 효과음재생기;
    [SerializeField] AudioSource 배경음악보조재생기;
    [SerializeField] AudioClip[] 타이틀음악;
    배경음악재생 음악;
    [SerializeField] AudioClip 클릭효과음, 직업교체효과음, 스킬장착효과음;

    Coroutine 등장, 아바타전환;
    Sprite[] 아바타대기;
    float 아바타대기시작, 아바타옆이동;
    장착기술? 마지막호버기술;
    Vector2 카드위치;
    참가연결 연결;
    const string 직업저장키 = "DivineWar.SelectedJob.V1";
    왕직업 고른직업 = 왕직업.지휘관;
    int 장착구성, 고른칸;
    static string 장착저장키(왕직업 직업) => $"DivineWar.Loadout.V1.{(int)직업}";
    CancellationTokenSource 연결시도;
    bool 이동중, 준비전달대기, 내준비, 로비상태전송;
    readonly (왕직업 직업, int 장착)?[] 참가준비 = new (왕직업, int)?[전장규칙.최대진영수];
    float 재시도시각;
    TMP_Text 준비버튼글;

    const string 닉네임키 = "DivineWar.Nickname";
    readonly string[] 참가이름 = new string[전장규칙.최대진영수];
    readonly int[] 참가색 = { 0, 1, 2, 3 };
    static readonly string[] 설정탭 = { "general", "sound", "controls", "graphics" };
    UnityEngine.UIElements.VisualElement 타이틀루트;
    readonly ulong?[] 마지막게스트들 = new ulong?[전장규칙.최대진영수];
    int 방내팀 = -1, 방자리수 = 참가연결.기본방인원, 참가마스크, 준비마스크;
    bool 호스트있는방;
    RectTransform 타이틀캔버스;
    bool 이름전달대기;

    static string 닉네임정리(string 이름)
    {
        var 결과 = new System.Text.StringBuilder(16);
        foreach (char 글자 in 이름 ?? "")
        {
            if (결과.Length == 16) break;
            if (!char.IsControl(글자) && !char.IsSurrogate(글자) && 글자 != '<' && 글자 != '>') 결과.Append(글자);
        }
        return 결과.ToString().Trim();
    }

    static string 닉네임 => 닉네임정리(PlayerPrefs.GetString(닉네임키, "플레이어"));
    static string 이름표시(string 이름, string 기본값) => string.IsNullOrWhiteSpace(이름) ? 기본값 : 이름;

    void 타이틀UI준비()
    {
        타이틀캔버스 = (RectTransform)메뉴카드.GetComponentInParent<Canvas>().transform;
        타이틀루트 = GetComponent<UIDocument>().rootVisualElement;
        타이틀루트.pickingMode = PickingMode.Ignore;
        타이틀루트.style.unityFont = 직업정보.font.sourceFontFile;
        제목글("version").text = "v" + Application.version;
        타이틀팝업(null);
        타이틀방표시();
        if (버전표시 != null) 버전표시.gameObject.SetActive(false);
        foreach (var 버튼 in new[] { 시작버튼, 디버그시작버튼, 방생성버튼, 참가버튼, 취소버튼, 멀티시작버튼 })
            if (버튼 != null) 버튼.gameObject.SetActive(false);
        참가코드.gameObject.SetActive(false);
        방상태.gameObject.SetActive(false);
        타이틀버튼("practice").clicked += () => 연습전시작(디버그: true);
        타이틀버튼("tutorial").clicked += () => 연습전시작(디버그: false);
        타이틀버튼("multiplayer").clicked += () => 타이틀팝업("multiplayer-panel");
        타이틀버튼("multiplayer-close").clicked += () => 타이틀팝업(null);
        타이틀버튼("host").clicked += () => { 타이틀팝업(null); 연결시작(방생성: true); };
        타이틀버튼("join").clicked += () => 타이틀팝업("join-panel");
        타이틀버튼("join-back").clicked += () => 타이틀팝업("multiplayer-panel");
        var 코드 = 타이틀루트.Q<TextField>("join-code");
        void 참가제출()
        {
            참가코드.text = 코드.value;
            타이틀팝업(null);
            연결시작();
        }
        타이틀버튼("join-submit").clicked += 참가제출;
        코드.RegisterCallback<KeyDownEvent>(입력 =>
        {
            if (입력.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { 입력.StopPropagation(); 참가제출(); }
        }, TrickleDown.TrickleDown);
        타이틀버튼("room-ready").clicked += 준비전환;
        타이틀버튼("room-seat-add").clicked += () => 방자리수변경(1);
        타이틀버튼("room-seat-remove").clicked += () => 방자리수변경(-1);
        방설정준비("map-width", 전장규칙.최소지도너비, 전장규칙.최대지도너비, 전장규칙.기본지도너비);
        방설정준비("resource-count", 24, 전장지도설정.최대원천수(로비지도.너비), 로비지도.원천수);
        방설정준비("trial-count", 0, 전장지도설정.최대시련수(로비지도.너비), 로비지도.시련수);
        지도설정표시();
        foreach (string 항목 in new[] { "map-width", "resource-count", "trial-count" })
            타이틀루트.Q<SliderInt>(항목).RegisterValueChangedCallback(_ => 지도설정변경());
        타이틀루트.Q<TextField>("map-seed").RegisterValueChangedCallback(_ => 지도설정변경());
        타이틀버튼("map-seed-reroll").clicked += () =>
        {
            if (연결?.방주인 != true || 이동중) return;
            타이틀루트.Q<TextField>("map-seed").value = 전장지도설정.새시드().ToString();
        };
        방설정준비("hall-health", 전장규칙.최소회관체력, 전장규칙.최대회관체력, 전장규칙.기본회관체력);
        방설정준비("peace-time", 0, 전장규칙.최대초반보호분, 0);
        타이틀버튼("room-leave").clicked += () => 방취소("");
        타이틀버튼("connect-cancel").clicked += () => 방취소("");
        타이틀버튼("room-code").clicked += () => GUIUtility.systemCopyBuffer = 연결?.코드 ?? "";
        for (int i = 0; i < 전장입장.진영색들.Length; i++)
        {
            int 색 = i;
            var 버튼 = 타이틀버튼($"color-{i}");
            버튼.style.backgroundColor = (Color)전장입장.진영색들[i];
            버튼.clicked += () => 색변경(색);
        }

        var 이름란 = 타이틀루트.Q<TextField>("nickname");
        타이틀버튼("settings").clicked += () =>
        {
            이름란.SetValueWithoutNotify(닉네임);
            설정켜기("general");
            타이틀팝업("settings-panel");
        };
        타이틀버튼("settings-close").clicked += () =>
        {
            PlayerPrefs.SetString(닉네임키, 이름표시(닉네임정리(이름란.value), "플레이어"));
            PlayerPrefs.Save();
            if (연결?.방주인 == true)
            {
                참가이름[0] = 닉네임;
                로비상태전송 = true;
            }
            else if (연결 != null) 이름전달대기 = true;
            타이틀팝업(null);
            타이틀방표시();
        };
        foreach (string 탭 in 설정탭) 타이틀버튼(탭 + "-tab").clicked += () => 설정켜기(탭);
        설정토글("deselect", "DivineWar.DeselectWorkersAfterOrder", 1);
        설정토글("keyboard", "DivineWar.KeyboardMovement", 0);
        설정토글("damage", "DivineWar.ShowDamageNumbers", 1);
        설정토글("shake", "DivineWar.ScreenShake", 1);
        음량설정("music", 전투음량설정.배경음악, 전투음량설정.배경음악변경);
        음량설정("effect", 전투음량설정.효과음, 음량 =>
        {
            전투음량설정.효과음변경(음량);
            if (효과음재생기 != null) 효과음재생기.volume = 음량;
        });
    }

    UnityEngine.UIElements.Button 타이틀버튼(string 이름) => 타이틀루트.Q<UnityEngine.UIElements.Button>(이름);
    Label 제목글(string 이름) => 타이틀루트.Q<Label>(이름);
    void 설정토글(string 항목, string 키, int 기본값)
    {
        var 토글 = 타이틀루트.Q<Toggle>(항목);
        토글.value = PlayerPrefs.GetInt(키, 기본값) != 0;
        토글.RegisterValueChangedCallback(변경 => PlayerPrefs.SetInt(키, 변경.newValue ? 1 : 0));
    }

    void 음량설정(string 이름, float 현재값, Action<float> 적용)
    {
        var 슬라이더 = 타이틀루트.Q<SliderInt>(이름);
        슬라이더.SetValueWithoutNotify(Mathf.RoundToInt(현재값 * 100));
        슬라이더.RegisterValueChangedCallback(변경 => 적용(변경.newValue / 100f));
    }

    void 설정켜기(string 선택)
    {
        foreach (string 탭 in 설정탭)
        {
            타이틀루트.Q(탭 + "-page").style.display = 탭 == 선택 ? DisplayStyle.Flex : DisplayStyle.None;
            타이틀버튼(탭 + "-tab").EnableInClassList("selected", 탭 == 선택);
        }
    }

    void 타이틀팝업(string 선택)
    {
        foreach (string 이름 in new[] { "multiplayer-panel", "join-panel", "settings-panel" })
            타이틀루트.Q(이름).style.display = 이름 == 선택 ? DisplayStyle.Flex : DisplayStyle.None;
        타이틀루트.Q("dialog").style.display = 선택 == null ? DisplayStyle.None : DisplayStyle.Flex;
        bool 팝업닫힘 = 선택 == null;
        메뉴카드.interactable = 팝업닫힘;
        메뉴카드.blocksRaycasts = 팝업닫힘;
        이전직업.interactable = 팝업닫힘;
        다음직업.interactable = 팝업닫힘;
        foreach (var 버튼 in 스킬칸버튼) 버튼.interactable = 팝업닫힘;
        foreach (var 버튼 in 스킬후보버튼) 버튼.interactable = 팝업닫힘;
        주메뉴활성갱신(팝업닫힘);
        if (선택 == "join-panel") 타이틀루트.Q<TextField>("join-code").Focus();
    }

    void 주메뉴활성갱신(bool 팝업닫힘)
    {
        bool 사용가능 = 팝업닫힘 && 연결시도 == null;
        bool 방밖 = 사용가능 && 연결 == null;
        타이틀버튼("practice").SetEnabled(방밖);
        타이틀버튼("multiplayer").SetEnabled(방밖);
        타이틀버튼("tutorial").SetEnabled(방밖);
        타이틀버튼("settings").SetEnabled(사용가능);
    }

    void 색변경(int 색)
    {
        if (연결 == null || 이동중 || 방내팀 < 0 || 사용중인색(색, 방내팀)) return;
        if (!연결.방주인 && !연결.보내기($"P{색}")) return;
        if (!연결.방주인) return;
        참가색[0] = 색;
        로비상태전송 = true;
        로비표시();
    }

    bool 사용중인색(int 색, int 제외팀)
    {
        int 색예약 = 호스트있는방 ? (1 << 방자리수) - 1 : 참가마스크;
        for (int 팀 = 0; 팀 < 참가색.Length; 팀++)
            if (팀 != 제외팀 && (색예약 & (1 << 팀)) != 0 && 참가색[팀] == 색) return true;
        return false;
    }

    void 방자리수변경(int 차이)
    {
        int 새자리수 = 방자리수 + 차이;
        if (이동중 || 연결?.자리수변경(새자리수) != true) return;
        if (차이 > 0)
        {
            int 자리 = 새자리수 - 1;
            int 색 = 자리;
            while (사용중인색(색, 자리)) 색 = (색 + 1) % 전장입장.진영색들.Length;
            참가색[자리] = 색;
        }
        방자리수 = 새자리수;
        로비상태전송 = true;
        타이틀방표시();
    }

    bool 모든게스트준비() => (참가마스크 & ~1 & ~준비마스크) == 0;

    void 타이틀방표시()
    {
        if (타이틀루트 == null) return;
        제목글("title-status").text = 연결 == null ? 방상태.text : "";
        타이틀버튼("connect-cancel").style.display = 연결시도 != null && 연결 == null ? DisplayStyle.Flex : DisplayStyle.None;
        타이틀루트.Q("room").style.display = 연결 == null ? DisplayStyle.None : DisplayStyle.Flex;
        주메뉴활성갱신(타이틀루트.Q("dialog").style.display == DisplayStyle.None);
        타이틀루트.EnableInClassList("in-room", 연결 != null);
        if (연결 == null) return;
        bool 호스트 = 연결.방주인;
        타이틀버튼("room-code").text = $"방 코드  {연결.코드}  ·  복사";
        for (int 팀 = 0; 팀 < 참가색.Length; 팀++)
        {
            var 글 = 제목글($"room-player-{팀}");
            글.parent.style.display = 팀 < 방자리수 ? DisplayStyle.Flex : DisplayStyle.None;
            bool 참가 = (참가마스크 & (1 << 팀)) != 0;
            bool AI자리 = 호스트있는방 && 팀 < 방자리수 && !참가;
            string 이름 = 이름표시(팀 == 방내팀 ? 닉네임 : 참가이름[팀], $"플레이어 {팀 + 1}");
            string 표시 = 팀 == 0 && 호스트있는방 ? "호스트"
                : (준비마스크 & (1 << 팀)) != 0 ? "준비 완료" : "준비 중";
            글.text = 참가 ? 이름 : AI자리 ? $"AI{팀}" : "빈자리";
            글.tooltip = 글.text;
            제목글($"room-status-{팀}").text = 참가 ? 표시 : AI자리 ? "준비 완료" : "입장 대기";
            글.style.color = 참가 || AI자리 ? (Color)전장입장.진영색들[참가색[팀]] : (Color)new Color32(230, 208, 180, 255);
        }
        타이틀루트.Q("host-rules").SetEnabled(호스트);
        타이틀버튼("map-seed-reroll").style.display = 호스트 ? DisplayStyle.Flex : DisplayStyle.None;
        타이틀루트.Q("hall-health").style.display = 호스트 ? DisplayStyle.Flex : DisplayStyle.None;
        타이틀루트.Q("peace-time").style.display = 호스트 ? DisplayStyle.Flex : DisplayStyle.None;
        타이틀루트.Q("room-seats").style.display = 호스트 ? DisplayStyle.Flex : DisplayStyle.None;
        if (호스트)
        {
            제목글("room-seat-count").text = $"플레이어 자리  {방자리수} / {전장규칙.최대진영수}";
            타이틀버튼("room-seat-remove").SetEnabled(연결.자리수변경가능(방자리수 - 1));
            타이틀버튼("room-seat-add").SetEnabled(연결.자리수변경가능(방자리수 + 1));
        }
        var 준비 = 타이틀버튼("room-ready");
        준비.text = 호스트 ? "게임 시작" : 내준비 ? "준비 취소" : "준비 완료";
        준비.SetEnabled(호스트 ? 모든게스트준비() : 연결.연결됨 && 방내팀 >= 0);
        for (int i = 0; i < 전장입장.진영색들.Length; i++)
        {
            var 색버튼 = 타이틀버튼($"color-{i}");
            bool 선택됨 = 방내팀 >= 0 && i == 참가색[방내팀];
            색버튼.EnableInClassList("selected", 선택됨);
            색버튼.SetEnabled(방내팀 >= 0 && !선택됨 && !사용중인색(i, 방내팀) && (호스트 || 연결.연결됨));
        }
    }

    static bool 이름읽기(string 부호, out string 이름)
    {
        try { 이름 = 닉네임정리(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(부호))); return true; }
        catch (FormatException) { 이름 = ""; return false; }
    }
    static string 이름부호(string 이름) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(이름 ?? ""));
    void Awake()
    {
        if (NetworkManager.Singleton == null) 통신관리자.gameObject.SetActive(true);
        if (전장입장.서버빌드)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 50;
            메뉴카드.transform.parent.gameObject.SetActive(false);
            return;
        }
        if (버전표시 != null) 버전표시.text = "v" + Application.version;
        카드위치 = ((RectTransform)메뉴카드.transform).anchoredPosition;
        if (클릭효과음 != null) 클릭효과음.LoadAudioData();
        if (직업교체효과음 != null) 직업교체효과음.LoadAudioData();
        if (스킬장착효과음 != null) 스킬장착효과음.LoadAudioData();
        이전직업.onClick.AddListener(() => 직업넘기기(-1));
        다음직업.onClick.AddListener(() => 직업넘기기(1));
        for (int i = 0; i < 스킬칸버튼.Length; i++)
        {
            int 칸 = i;
            스킬칸버튼[i].onClick.AddListener(() =>
            {
                효과음재생(클릭효과음);
                고른칸 = 칸;
                장착갱신();
            });
            스킬칸버튼[i].호버시작 += () => 스킬호버(왕직업목록.후보번호(장착구성, 칸));
        }
        for (int i = 0; i < 스킬후보버튼.Length; i++)
        {
            int 후보 = i;
            스킬후보버튼[i].onClick.AddListener(() => 스킬장착(후보));
            스킬후보버튼[i].호버시작 += () => 스킬호버(후보);
        }
        시작버튼.onClick.AddListener(() => 연습전시작(디버그: true));
        if (디버그시작버튼 == null)
            디버그시작버튼 = 메뉴카드.transform.Find("디버그 플레이")?.GetComponent<Button>();
        if (디버그시작버튼 != null)
            디버그시작버튼.onClick.AddListener(() => 연습전시작(디버그: true));
        방생성버튼.onClick.AddListener(() =>
        {
            효과음재생(클릭효과음);
            연결시작(방생성: true);
        });
        참가버튼.onClick.AddListener(() =>
        {
            효과음재생(클릭효과음);
            연결시작();
        });
        취소버튼.onClick.AddListener(() =>
        {
            효과음재생(클릭효과음);
            방취소("");
        });
        if (멀티시작버튼 != null)
        {
            준비버튼글 = 멀티시작버튼.GetComponentInChildren<TMP_Text>(true);
            멀티시작버튼.onClick.AddListener(준비전환);
        }
    }

    void OnEnable()
    {
        if (!Application.isEditor) Application.runInBackground = true;
        if (전장입장.서버빌드) return;
        타이틀UI준비();
        if (효과음재생기 != null) 효과음재생기.volume = 전투음량설정.효과음;
        if (배경음악재생기 != null && 배경음악보조재생기 != null)
            음악 = new 배경음악재생(배경음악재생기, 배경음악보조재생기);
        등장 = StartCoroutine(메뉴등장.재생((RectTransform)메뉴카드.transform, 메뉴카드, 카드위치));
        var 저장직업 = (왕직업)PlayerPrefs.GetInt(직업저장키, (int)왕직업.지휘관);
        직업고르기(왕직업목록.장착가능(저장직업) ? 저장직업 : 왕직업.지휘관);
        방취소("");
    }

    void OnDisable()
    {
        음악?.정지();
        음악 = null;
        if (효과음재생기 != null) 효과음재생기.Stop();
        if (등장 != null) StopCoroutine(등장);
        아바타전환정리();
        연결정리();
    }

    void Update()
    {
        if (이동중) return;
        음악?.갱신(타이틀음악, Time.unscaledDeltaTime);
        if (전장입장.서버빌드)
        {
            if (연결 == null && 연결시도 == null && Time.realtimeSinceStartup >= 재시도시각) 연결시작();
        }
        else
        {
            아바타갱신();
            float 카드배율 = Mathf.Clamp((타이틀캔버스.rect.width * .34f - 34f) / 470f, .55f, 1f);
            메뉴카드.transform.localScale = new Vector3(카드배율, 카드배율, 1);
        }
        if (연결 == null) return;
        if (연결.오류 != null) { 방취소(연결.오류); return; }
        if (연결.서버권한)
        {
            서버준비갱신();
            return;
        }
        if (연결.연결됨)
        {
            if (이름전달대기) 이름전달대기 = !연결.보내기("N" + 이름부호(닉네임));
            if (멀티시작버튼 != null) 멀티시작버튼.interactable = true;
            if (준비전달대기)
                준비전달대기 = !연결.보내기(내준비 ? "J" + 준비부호((고른직업, 장착구성)) : "J-");
        }
        while (연결.받기(out int 팀, out string 문장))
        {
            if (팀 != -1) continue;
            var 값 = 문장.Split(',');
            if (값[0] == "I")
            {
                방상태읽기(값);
                continue;
            }
            const int 시작머리길이 = 6;
            if (값[0] != "R" || 값.Length is < 시작머리길이 + 2 or > 시작머리길이 + 전장규칙.최대진영수
                || !int.TryParse(값[1], out int 내진영) || (uint)내진영 >= (uint)(값.Length - 시작머리길이)
                || !전장지도설정.읽기(값, 2, out var 확정지도)) continue;
            var 선택들 = new (왕직업, int)[값.Length - 시작머리길이];
            bool 유효 = true;
            for (int i = 0; i < 선택들.Length; i++) 유효 &= 준비읽기(값[i + 시작머리길이], out 선택들[i]);
            if (!유효) continue;
            로비지도 = 확정지도;
            경기입장(내진영, 선택들, false);
            return;
        }
    }

    void 방상태읽기(string[] 값)
    {
        const int 머리길이 = 10;
        if (값.Length != 머리길이 + 전장규칙.최대진영수 * 2
            || !int.TryParse(값[1], out int 내자리) || (uint)내자리 >= 전장규칙.최대진영수
            || !int.TryParse(값[5], out int 자리수) || 자리수 is < 참가연결.기본방인원 or > 전장규칙.최대진영수
            || !int.TryParse(값[2], out int 참가) || (uint)참가 >= (1 << 자리수)
            || !int.TryParse(값[3], out int 준비) || (준비 & 참가) != 준비
            || (참가 & (1 << 내자리)) == 0 || 값[4] is not ("0" or "1")
            || !전장지도설정.읽기(값, 6, out var 설정)) return;
        var 이름들 = new string[참가이름.Length];
        var 색들 = new int[참가색.Length];
        for (int i = 0; i < 이름들.Length; i++)
        {
            if (!이름읽기(값[머리길이 + i * 2], out 이름들[i])
                || !int.TryParse(값[머리길이 + i * 2 + 1], out 색들[i])
                || (uint)색들[i] >= 전장입장.진영색들.Length) return;
        }
        방내팀 = 내자리;
        방자리수 = 자리수;
        참가마스크 = 참가;
        준비마스크 = 준비;
        호스트있는방 = 값[4] == "1";
        로비지도 = 설정;
        지도설정표시();
        Array.Copy(이름들, 참가이름, 이름들.Length);
        Array.Copy(색들, 참가색, 색들.Length);
        타이틀방표시();
    }

    static string 준비부호((왕직업 직업, int 장착) 준비) => $"{(int)준비.직업}:{준비.장착}";

    static bool 준비읽기(string 값, out (왕직업 직업, int 장착) 준비)
    {
        준비 = default;
        var 항목 = 값.Split(':');
        if (항목.Length != 2 || !int.TryParse(항목[0], out int 번호) || !int.TryParse(항목[1], out int 장착)) return false;
        var 직업 = (왕직업)번호;
        if (!왕직업목록.유효장착(직업, 장착)) return false;
        준비 = (직업, 장착);
        return true;
    }

    void 서버준비갱신()
    {
        for (int 팀 = 연결.원격팀시작; 팀 < 연결.참가슬롯수; 팀++)
        {
            var 접속번호 = 연결.원격참가자번호(팀);
            if (접속번호 == 마지막게스트들[팀]) continue;
            마지막게스트들[팀] = 접속번호;
            참가준비[팀] = null;
            참가이름[팀] = "";
            int 비트 = 1 << 팀;
            참가마스크 &= ~비트;
            준비마스크 &= ~비트;
            if (접속번호.HasValue)
            {
                if (!연결.방주인)
                {
                    int 색 = 팀;
                    while (사용중인색(색, 팀)) 색 = (색 + 1) % 전장입장.진영색들.Length;
                    참가색[팀] = 색;
                }
                참가마스크 |= 비트;
            }
            로비상태전송 = true;
        }
        while (연결.받기(out int 팀, out string 문장))
        {
            if (팀 < 연결.원격팀시작 || 팀 >= 연결.참가슬롯수 || !연결.원격참가자있음(팀) || 문장.Length < 1) continue;
            if (문장[0] == 'N' && 이름읽기(문장.Substring(1), out var 이름))
            {
                참가이름[팀] = 이름;
                로비상태전송 = true;
                continue;
            }
            if (문장[0] == 'P' && int.TryParse(문장.Substring(1), out int 색) && (uint)색 < 전장입장.진영색들.Length
                && !사용중인색(색, 팀))
            {
                참가색[팀] = 색;
                로비상태전송 = true;
                continue;
            }
            if (문장[0] != 'J' || 문장.Length < 2) continue;
            if (문장 == "J-") 참가준비[팀] = null;
            else if (준비읽기(문장.Substring(1), out var 선택)) 참가준비[팀] = 선택;
            else continue;
            if (참가준비[팀].HasValue) 준비마스크 |= 1 << 팀;
            else 준비마스크 &= ~(1 << 팀);
            로비상태전송 = true;
        }
        if (연결.전용서버 && 준비마스크 == (1 << 연결.참가슬롯수) - 1)
        {
            전장시작전송(연결.열린자리수);
            return;
        }
        if (!로비상태전송) return;
        로비상태전송 = false;
        var 참가정보 = new string[참가이름.Length * 2];
        for (int 팀 = 0; 팀 < 참가이름.Length; 팀++)
        {
            참가정보[팀 * 2] = 이름부호(참가이름[팀]);
            참가정보[팀 * 2 + 1] = 참가색[팀].ToString();
        }
        string 목록 = string.Join(",", 참가정보);
        for (int 팀 = 연결.원격팀시작; 팀 < 연결.참가슬롯수; 팀++)
            if (연결.원격참가자있음(팀))
                연결.팀에보내기(팀, $"I,{팀},{참가마스크},{준비마스크},{(연결.방주인 ? 1 : 0)},{연결.열린자리수},{로비지도.부호},{목록}");
        if (연결.방주인) 로비표시();
    }

    void 준비전환()
    {
        if (연결 == null || 방내팀 < 0 || (!연결.방주인 && !연결.연결됨) || 이동중) return;
        효과음재생(클릭효과음);
        if (연결.방주인)
        {
            for (int 팀 = 연결.원격팀시작; 팀 < 연결.열린자리수; 팀++)
            {
                if (!연결.원격참가자있음(팀)) continue;
                if (!참가준비[팀].HasValue || 마지막게스트들[팀] != 연결.원격참가자번호(팀)) return;
            }
            참가준비[0] = (고른직업, 장착구성);
            전장시작전송(연결.열린자리수);
            return;
        }
        준비기록(!내준비);
    }

    void 준비기록(bool 준비)
    {
        내준비 = 준비;
        if (연결.방주인)
        {
            참가준비[0] = 준비 ? (고른직업, 장착구성) : null;
            로비상태전송 = true;
        }
        else 준비전달대기 = true;
        로비표시();
    }

    void 로비표시()
    {
        if (준비버튼글 != null) 준비버튼글.text = 내준비 ? "준비 취소" : "준비 완료";
        방상태.text = 내준비 ? "준비 완료" : "준비 중";
        타이틀방표시();
    }

    void 전장시작전송(int 인원)
    {
        지도설정변경(확정: true);
        int AI팀들 = 0;
        var 선택들 = new (왕직업 직업, int 장착)[인원];
        for (int 팀 = 0; 팀 < 인원; 팀++)
        {
            if (팀 < 연결.원격팀시작 || 연결.원격참가자있음(팀))
            {
                선택들[팀] = 참가준비[팀].Value;
                continue;
            }
            AI팀들 |= 1 << 팀;
            참가이름[팀] = $"AI{팀}";
            선택들[팀] = (왕직업.아처, 왕직업목록.기본장착);
        }
        string 직업목록 = string.Join(",", Array.ConvertAll(선택들, 준비부호));
        for (int 팀 = 연결.원격팀시작; 팀 < 인원; 팀++)
        {
            if ((AI팀들 & (1 << 팀)) != 0 || 연결.팀에보내기(팀, $"R,{팀},{로비지도.부호},{직업목록}")) continue;
            방취소("전장 시작 정보를 전달하지 못했습니다.");
            return;
        }
        연결.경기시작();
        경기입장(연결.방주인 ? 0 : -1, 선택들, true, AI팀들: AI팀들);
    }

    void 연습전시작(bool 디버그)
    {
        if (연결 != null || 연결시도 != null) return;
        var 직업들 = 왕직업목록.선택;
        var 상대 = 직업들[UnityEngine.Random.Range(0, 직업들.Length)];
        전장이동(0, (고른직업, 장착구성), (상대, 왕직업목록.기본장착), 디버그연습전: 디버그);
    }

    void 전장이동(int 팀, (왕직업 직업, int 장착) 청록, (왕직업 직업, int 장착) 적색, bool 디버그연습전 = false)
        => 경기입장(팀, new[] { 청록, 적색 }, false, 디버그연습전);

    void 경기입장(int 팀, (왕직업 직업, int 장착)[] 선택들, bool 서버입장, bool 디버그연습전 = false, int AI팀들 = 0)
    {
        if (이동중) return;
        이동중 = true;
        전장입장.대기 = new 전장입장
        {
            연결 = 연결, 참가직업들 = 선택들, 내팀 = 팀,
            디버그연습전 = 디버그연습전 && 연결 == null,
            닉네임들 = 서버입장 ? 참가이름[..선택들.Length] : null,
            색들 = 서버입장 ? 참가색[..선택들.Length] : null, AI팀마스크 = AI팀들,
            지도설정 = 연결 == null ? 전장지도설정.기본 : 로비지도,
            회관체력 = 방설정값("hall-health", 전장규칙.기본회관체력),
            보호시간 = 방설정값("peace-time", 0) * 60
        };
        연결 = null;
        SceneManager.LoadScene("Main");
    }

    void 지도설정변경(bool 확정 = false)
    {
        if (연결?.방주인 != true || 이동중 || 타이틀루트 == null) return;
        var 시드칸 = 타이틀루트.Q<TextField>("map-seed");
        if (!int.TryParse(시드칸.value, out int 시드))
        {
            시드 = 로비지도.시드;
            if (확정) 시드칸.SetValueWithoutNotify(시드.ToString());
        }
        int 값(string 이름, int 기본값) => 확정 ? 방설정값(이름, 기본값) : 타이틀루트.Q<SliderInt>(이름).value;
        로비지도 = 전장지도설정.제한(값("map-width", 로비지도.너비), 값("resource-count", 로비지도.원천수),
            시드, 값("trial-count", 로비지도.시련수));
        지도설정표시(시드반영: 확정);
        로비상태전송 = true;
    }

    void 지도설정표시(bool 시드반영 = true)
    {
        if (타이틀루트 == null) return;
        타이틀루트.Q<SliderInt>("map-width").SetValueWithoutNotify(로비지도.너비);
        var 자원 = 타이틀루트.Q<SliderInt>("resource-count");
        var 시련 = 타이틀루트.Q<SliderInt>("trial-count");
        자원.SetValueWithoutNotify(로비지도.원천수);
        자원.highValue = 전장지도설정.최대원천수(로비지도.너비);
        자원.SetValueWithoutNotify(로비지도.원천수);
        시련.SetValueWithoutNotify(로비지도.시련수);
        시련.highValue = 전장지도설정.최대시련수(로비지도.너비);
        시련.SetValueWithoutNotify(로비지도.시련수);
        if (시드반영) 타이틀루트.Q<TextField>("map-seed").SetValueWithoutNotify(로비지도.시드.ToString());
    }

    void 방설정준비(string 이름, int 최소, int 최대, int 기본값)
    {
        var 슬라이더 = 타이틀루트.Q<SliderInt>(이름);
        슬라이더.highValue = 최대;
        슬라이더.lowValue = 최소;
        슬라이더.SetValueWithoutNotify(기본값);
    }

    int 방설정값(string 이름, int 기본값)
    {
        if (연결?.방주인 != true) return 기본값;
        var 슬라이더 = 타이틀루트.Q<SliderInt>(이름);
        // Game Start can be clicked while the slider's delayed numeric field is still focused.
        if (int.TryParse(슬라이더.Q<TextField>()?.text, out int 입력))
            return Mathf.Clamp(입력, 슬라이더.lowValue, 슬라이더.highValue);
        return 슬라이더.value;
    }

    void 직업넘기기(int 방향)
    {
        var 선택 = 왕직업목록.선택;
        int 번호 = Array.IndexOf(선택, 고른직업);
        var 직업 = 선택[(번호 + 방향 + 선택.Length) % 선택.Length];
        효과음재생(직업교체효과음);
        직업화면갱신(직업);
        if (타이틀문장 == null) return;
        if (아바타전환 != null) StopCoroutine(아바타전환);
        아바타전환 = StartCoroutine(아바타넘기기(직업, 방향));
    }

    void 직업고르기(왕직업 직업)
    {
        직업화면갱신(직업);
        아바타전환정리();
        아바타외형갱신(직업);
    }

    void 직업화면갱신(왕직업 직업)
    {
        고른직업 = 직업;
        고른칸 = 0;
        마지막호버기술 = null;
        PlayerPrefs.SetInt(직업저장키, (int)직업);
        장착구성 = 왕직업목록.장착정리(직업, PlayerPrefs.GetInt(장착저장키(직업), 왕직업목록.기본장착));
        직업정보.text = 직업.ToString();
        장착갱신();
        준비갱신전달();
    }

    void 아바타외형갱신(왕직업 직업)
    {
        if (타이틀문장 == null) return;
        아바타대기 = 왕외형목록.가져오기()?.표시외형(직업)?.대기;
        아바타대기시작 = Time.unscaledTime;
        타이틀문장.sprite = 아바타대기?.Length == 120 ? 아바타대기[30] : null;
    }

    void 아바타갱신()
    {
        if (타이틀문장 == null) return;
        if (타이틀카메라 != null)
        {
            var 선택중심 = (이전직업.transform.position + 다음직업.transform.position) * .5f;
            float 가로 = 타이틀카메라.WorldToViewportPoint(선택중심).x;
            타이틀문장.transform.position = 타이틀카메라.ViewportToWorldPoint(new Vector3(가로 + 아바타옆이동, .47f, 10));
        }
        if (아바타대기?.Length == 120)
        {
            int 프레임 = (int)((Time.unscaledTime - 아바타대기시작) * 12.5f) % 15;
            타이틀문장.sprite = 아바타대기[30 + 프레임];
        }
    }

    IEnumerator 아바타넘기기(왕직업 직업, int 방향)
    {
        const float 간격 = .045f;
        yield return 아바타전환구간(.13f, 0, -방향 * 간격);
        아바타외형갱신(직업);
        아바타옆이동 = 방향 * 간격;
        yield return 아바타전환구간(.23f, 1, 0);
        아바타전환 = null;
    }

    IEnumerator 아바타전환구간(float 길이, float 목표알파, float 목표이동)
    {
        if (타이틀문장 == null) yield break;
        float 시작알파 = 타이틀문장.color.a;
        float 시작이동 = 아바타옆이동;
        float 시작시각 = Time.unscaledTime;
        for (float 경과 = 0; 경과 < 길이; 경과 = Time.unscaledTime - 시작시각)
        {
            if (타이틀문장 == null) yield break;
            아바타알파(Mathf.SmoothStep(시작알파, 목표알파, 경과 / 길이));
            아바타옆이동 = Mathf.SmoothStep(시작이동, 목표이동, 경과 / 길이);
            yield return null;
        }
        아바타알파(목표알파);
        아바타옆이동 = 목표이동;
    }

    void 아바타알파(float 알파)
    {
        if (타이틀문장 == null) return;
        var 색 = 타이틀문장.color;
        색.a = 알파;
        타이틀문장.color = 색;
    }

    void 아바타전환정리()
    {
        if (아바타전환 != null) StopCoroutine(아바타전환);
        아바타전환 = null;
        아바타옆이동 = 0;
        아바타알파(1);
    }

    void 스킬장착(int 후보)
    {
        if ((uint)후보 >= 왕직업목록.장착후보수(고른직업)) return;
        int 변경구성 = 왕직업목록.장착변경(장착구성, 고른칸, 후보);
        if (변경구성 == 장착구성)
        {
            효과음재생(클릭효과음);
            return;
        }
        효과음재생(스킬장착효과음);
        장착구성 = 변경구성;
        PlayerPrefs.SetInt(장착저장키(고른직업), 장착구성);
        PlayerPrefs.Save();
        장착갱신();
        준비갱신전달();
    }

    void 준비갱신전달()
    {
        if (연결 != null && 내준비) 준비기록(false);
    }

    void 효과음재생(AudioClip 소리)
    {
        if (효과음재생기 != null && 소리 != null) 효과음재생기.PlayOneShot(소리);
    }

    void 장착갱신()
    {
        int 고른후보 = 왕직업목록.후보번호(장착구성, 고른칸);
        int 장착번호들 = 0;
        for (int i = 0; i < 스킬칸버튼.Length; i++)
        {
            int 후보 = 왕직업목록.후보번호(장착구성, i);
            var 기술 = 왕직업목록.후보(고른직업, 후보);
            장착번호들 |= 1 << 후보;
            스킬칸버튼[i].표시(왕스킬아이콘목록.가져오기(기술), true, i == 고른칸);
        }
        for (int i = 0; i < 스킬후보버튼.Length; i++)
        {
            var 버튼 = 스킬후보버튼[i];
            bool 표시 = i < 왕직업목록.장착후보수(고른직업);
            버튼.gameObject.SetActive(표시);
            if (!표시) continue;
            var 기술 = 왕직업목록.후보(고른직업, i);
            버튼.표시(왕스킬아이콘목록.가져오기(기술), (장착번호들 & (1 << i)) != 0, i == 고른후보);
        }
        스킬설명표시(마지막호버기술 ?? 왕직업목록.후보(고른직업, 고른후보));
    }

    void 스킬호버(int 후보)
    {
        var 기술 = 왕직업목록.후보(고른직업, 후보);
        마지막호버기술 = 기술;
        스킬설명표시(기술);
    }

    void 스킬설명표시(장착기술 기술)
    {
        var 설명 = 왕직업목록.정보(기술);
        var 대기 = 설명.쿨다운 > 0 ? $"  ·  재사용 대기 시간 {설명.쿨다운}초" : "";
        장착설명.text = $"<color=#FFD99B>{설명.이름}{대기}</color>\n{설명.설명}";
    }

    async void 연결시작(bool 방생성 = false)
    {
        if (연결시도 != null || 연결 != null || 이동중) return;
        using var 시도 = new CancellationTokenSource();
        연결시도 = 시도;
        if (!전장입장.서버빌드)
        {
            Application.runInBackground = true;
            버튼활성(false);
            취소버튼.gameObject.SetActive(타이틀루트 == null);
            방상태.text = 방생성 ? "방을 생성하는 중…" : "방에 연결하는 중…";
            타이틀방표시();
        }
        try
        {
#if DIVINEWAR_DEDICATED
            var 새연결 = await 참가연결.서버열기Async(시도.Token);
#else
            var 새연결 = 방생성
                ? await 참가연결.방열기Async(시도.Token)
                : await 참가연결.참가Async(참가코드.text, 시도.Token);
#endif
            if (시도.IsCancellationRequested)
            {
                새연결.Dispose();
                return;
            }
            연결 = 새연결;
            if (연결.전용서버) Debug.Log($"[DivineWar] JOIN_CODE={연결.코드}");
            else
            {
                if (연결.방주인) 참가코드.text = 연결.코드;
                if (멀티시작버튼 != null)
                {
                    멀티시작버튼.gameObject.SetActive(타이틀루트 == null);
                    멀티시작버튼.interactable = 연결.방주인 || 연결.연결됨;
                }
                준비전달대기 = 이름전달대기 = !연결.방주인;
                호스트있는방 = 연결.방주인;
                if (연결.방주인)
                {
                    로비지도 = 전장지도설정.기본;
                    지도설정표시();
                    방내팀 = 0;
                    방자리수 = 연결.열린자리수;
                    참가마스크 = 1;
                    참가이름[0] = 닉네임;
                }
                로비상태전송 = 연결.방주인;
                로비표시();
            }
        }
        catch (Exception 오류)
        {
            if (시도.IsCancellationRequested) return;
            string 작업 = 방생성 || 전장입장.서버빌드 ? "방 생성" : "방 참가";
            var 진단 = new System.Text.StringBuilder($"{작업} 실패");
            for (var 원인 = 오류; 원인 != null; 원인 = 원인.InnerException)
            {
                진단.Append(" → ").Append(원인.GetType().Name);
                if (원인 is SessionException 세션오류) 진단.Append('/').Append(세션오류.Error);
                if (원인 is Unity.Services.Core.RequestFailedException 요청오류) 진단.Append('/').Append(요청오류.ErrorCode);
            }
            Debug.LogWarning(진단.ToString());
            방취소(방생성 ? "방을 생성할 수 없습니다. 연결을 확인하고 다시 시도해 주세요." : 오류안내(오류));
        }
        finally
        {
            if (연결시도 == 시도) 연결시도 = null;
            타이틀방표시();
        }
    }

    static string 오류안내(Exception 오류)
    {
        for (var 원인 = 오류; 원인 != null; 원인 = 원인.InnerException)
        {
            if (원인 is LobbyServiceException { Reason: LobbyExceptionReason.LobbyFull }
                || 원인 is SessionException { Error: SessionError.Unknown } && 원인.Message.IndexOf("full", StringComparison.OrdinalIgnoreCase) >= 0)
                return "방이 가득 찼습니다.";
            if (원인 is FormatException or SessionException { Error: SessionError.InvalidSessionIdentifier or SessionError.InvalidParameter })
                return "참가 코드를 다시 확인해 주세요.";
            if (원인 is SessionException { Error: SessionError.SessionNotFound or SessionError.SessionDeleted })
                return "방을 찾을 수 없습니다. 코드를 확인해 주세요.";
            if (원인 is SessionException { Error: SessionError.SessionConflict })
                return "방 참가 요청이 충돌했습니다. 잠시 후 다시 시도해 주세요.";
            if (원인 is InvalidOperationException { Message: "상대와 게임 버전이 다릅니다." }) return 원인.Message;
        }
        return "온라인 방에 연결할 수 없습니다. 네트워크를 확인하고 다시 시도해 주세요.";
    }

    void 방취소(string 문장)
    {
        if (연결?.방주인 == true) 참가코드.text = "";
        연결정리();
        준비전달대기 = 내준비 = 로비상태전송 = 호스트있는방 = false;
        Array.Clear(참가준비, 0, 참가준비.Length);
        Array.Clear(참가이름, 0, 참가이름.Length);
        for (int 팀 = 0; 팀 < 참가색.Length; 팀++) 참가색[팀] = 팀;
        Array.Clear(마지막게스트들, 0, 마지막게스트들.Length);
        방내팀 = -1;
        방자리수 = 참가연결.기본방인원;
        참가마스크 = 준비마스크 = 0;
        이름전달대기 = false;
        if (전장입장.서버빌드)
        {
            Debug.LogWarning($"[DivineWar] {문장}");
            재시도시각 = Time.realtimeSinceStartup + 5f;
            return;
        }
        방상태.text = 문장;
        취소버튼.gameObject.SetActive(false);
        if (멀티시작버튼 != null)
        {
            멀티시작버튼.gameObject.SetActive(false);
            멀티시작버튼.interactable = false;
        }
        버튼활성(true);
        타이틀방표시();
    }

    void 연결정리()
    {
        연결시도?.Cancel();
        연결시도 = null;
        연결?.Dispose();
        연결 = null;
    }

    void 버튼활성(bool 켜짐)
    {
        시작버튼.interactable = 켜짐;
        if (디버그시작버튼 != null) 디버그시작버튼.interactable = 켜짐;
        방생성버튼.interactable = 켜짐;
        참가버튼.interactable = 켜짐;
        참가코드.readOnly = !켜짐;
    }
}

