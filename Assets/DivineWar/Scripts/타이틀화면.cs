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
    public int 내팀;
    public string[] 닉네임들;
    public int[] 색들;
    public bool AI상대;
    public int 자원생성률 = 100, 회관체력률 = 100, 보호시간, 지도크기 = 100;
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
    bool 이동중, 준비전달대기, 내준비, 상대준비, 로비상태전송;
    readonly (왕직업 직업, int 장착)?[] 참가준비 = new (왕직업, int)?[2];
    float 재시도시각;
    TMP_Text 준비버튼글;

    const string 닉네임키 = "DivineWar.Nickname";
    readonly string[] 참가이름 = { "", "" };
    readonly int[] 참가색 = { 0, 1 };
    static readonly string[] 설정탭 = { "general", "sound", "controls", "graphics" };
    UnityEngine.UIElements.VisualElement 타이틀루트;
    ulong? 마지막게스트;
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
            타이틀팝업(null);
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
        메뉴카드.interactable = 선택 == null;
        메뉴카드.blocksRaycasts = 선택 == null;
        타이틀루트.Q("main-actions").SetEnabled(선택 == null && 연결 == null && 연결시도 == null);
        if (선택 == "join-panel") 타이틀루트.Q<TextField>("join-code").Focus();
    }

    void 색변경(int 색)
    {
        if (연결 == null) return;
        int 팀 = 연결.방주인 ? 0 : 1;
        if (색 == 참가색[1 - 팀]) return;
        if (!연결.방주인 && !연결.보내기($"P{색}")) return;
        if (!연결.방주인) return;
        참가색[0] = 색;
        로비상태전송 = true;
        로비표시();
    }

    void 타이틀방표시()
    {
        if (타이틀루트 == null) return;
        제목글("title-status").text = 연결 == null ? 방상태.text : "";
        타이틀버튼("connect-cancel").style.display = 연결시도 != null && 연결 == null ? DisplayStyle.Flex : DisplayStyle.None;
        타이틀루트.Q("room").style.display = 연결 == null ? DisplayStyle.None : DisplayStyle.Flex;
        타이틀루트.Q("main-actions").style.display = 연결 == null ? DisplayStyle.Flex : DisplayStyle.None;
        타이틀루트.Q("main-actions").SetEnabled(연결시도 == null);
        타이틀루트.EnableInClassList("in-room", 연결 != null);
        if (연결 == null) return;
        bool 호스트 = 연결.방주인;
        int 팀 = 호스트 ? 0 : 1;
        string 내이름 = 이름표시(닉네임, "플레이어");
        string 상대이름 = 호스트 && !연결.원격참가자있음(1) ? "AI1" : 이름표시(참가이름[1 - 팀], 호스트 ? "게스트" : "호스트");
        타이틀버튼("room-code").text = $"방 코드  {연결.코드}  ·  복사";
        제목글("room-self").text = $"{내이름}  ·  {(호스트 ? "호스트" : 내준비 ? "준비 완료" : "준비 중")}";
        제목글("room-peer").text = $"{상대이름}  ·  {(상대준비 || (호스트 && !연결.원격참가자있음(1)) ? "준비 완료" : "준비 중")}";
        제목글("room-self").style.color = (Color)전장입장.진영색들[참가색[팀]];
        제목글("room-peer").style.color = (Color)전장입장.진영색들[참가색[1 - 팀]];
        타이틀루트.Q("host-rules").style.display = 호스트 ? DisplayStyle.Flex : DisplayStyle.None;
        var 준비 = 타이틀버튼("room-ready");
        준비.text = 호스트 ? "게임 시작" : 내준비 ? "준비 취소" : "준비 완료";
        준비.SetEnabled(호스트 ? 상대준비 || !연결.원격참가자있음(1) : 연결.연결됨);
        for (int i = 0; i < 전장입장.진영색들.Length; i++)
            타이틀버튼($"color-{i}").SetEnabled(i != 참가색[1 - 팀] && i != 참가색[팀] && (호스트 || 연결.연결됨));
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
            if (팀 == -1 && 문장 is "L0" or "L1")
            {
                상대준비 = 문장 == "L1";
                로비표시();
                continue;
            }
            var 값 = 문장.Split(',');
            if (팀 == -1 && 값.Length == 4 && 값[0] == "I" && 이름읽기(값[1], out var 호스트이름)
                && int.TryParse(값[2], out int 호스트색) && int.TryParse(값[3], out int 게스트색)
                && (uint)호스트색 < 전장입장.진영색들.Length && (uint)게스트색 < 전장입장.진영색들.Length)
            {
                참가이름[0] = 호스트이름;
                참가색[0] = 호스트색;
                참가색[1] = 게스트색;
                타이틀방표시();
                continue;
            }
            if (팀 != -1 || 값.Length != 4 || 값[0] != "R"
                || !int.TryParse(값[1], out int 내진영) || 내진영 is < 0 or > 1
                || !준비읽기(값[2], out var 청) || !준비읽기(값[3], out var 적)) continue;
            전장이동(내진영, 청, 적);
            return;
        }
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
        if (연결.방주인 && 연결.원격참가자번호(1) != 마지막게스트)
        {
            마지막게스트 = 연결.원격참가자번호(1);
            참가준비[1] = null;
            참가이름[1] = "";
            상대준비 = false;
            로비상태전송 = true;
            타이틀방표시();
        }
        while (연결.받기(out int 팀, out string 문장))
        {
            if (팀 < 연결.원격팀시작 || 팀 >= 참가준비.Length || 문장.Length < 1) continue;
            if (문장[0] == 'N' && 이름읽기(문장.Substring(1), out var 이름))
            {
                참가이름[팀] = 이름;
                로비상태전송 = true;
                continue;
            }
            if (문장[0] == 'P' && int.TryParse(문장.Substring(1), out int 색) && (uint)색 < 전장입장.진영색들.Length
                && 색 != 참가색[1 - 팀])
            {
                참가색[팀] = 색;
                로비상태전송 = true;
                continue;
            }
            if (문장[0] != 'J' || 문장.Length < 2) continue;
            if (문장 == "J-") 참가준비[팀] = null;
            else if (준비읽기(문장.Substring(1), out var 선택)) 참가준비[팀] = 선택;
            else continue;
            로비상태전송 = true;
        }
        if (!연결.연결됨) return;

        if (참가준비[0].HasValue && 참가준비[1].HasValue)
        {
            전장시작전송();
            return;
        }
        if (!로비상태전송) return;
        로비상태전송 = false;
        for (int 팀 = 연결.원격팀시작; 팀 < 참가준비.Length; 팀++)
        {
            연결.팀에보내기(팀, 참가준비[1 - 팀].HasValue || 연결.방주인 ? "L1" : "L0");
            연결.팀에보내기(팀, $"I,{이름부호(참가이름[0])},{참가색[0]},{참가색[1]}");
        }
        if (!연결.방주인) return;
        상대준비 = 참가준비[1].HasValue;
        로비표시();
    }

    void 준비전환()
    {
        if (연결 == null || (!연결.방주인 && !연결.연결됨) || 이동중) return;
        효과음재생(클릭효과음);
        if (연결.방주인)
        {
            if (연결.원격참가자있음(1) && !참가준비[1].HasValue) return;
            참가준비[0] = (고른직업, 장착구성);
            if (!연결.원격참가자있음(1))
            {
                참가이름[1] = "AI1";
                연결.경기시작();
                전장이동(0, 참가준비[0].Value, (왕직업.아처, 왕직업목록.기본장착), AI상대: true);
            }
            else 전장시작전송();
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
        string 내상태 = 내준비 ? "준비 완료" : "준비 중";
        string 상대상태 = 연결.방주인 && !연결.연결됨 ? "입장 대기" : 상대준비 ? "준비 완료" : "준비 중";
        방상태.text = $"코드 {연결.코드} · 나 {내상태} · 상대 {상대상태}";
        타이틀방표시();
    }

    void 전장시작전송()
    {
        var 청록 = 참가준비[0].Value;
        var 적색 = 참가준비[1].Value;
        for (int 팀 = 연결.원격팀시작; 팀 < 참가준비.Length; 팀++)
        {
            if (연결.팀에보내기(팀, $"R,{팀},{준비부호(청록)},{준비부호(적색)}")) continue;
            방취소("전장 시작 정보를 전달하지 못했습니다.");
            return;
        }
        연결.경기시작();
        전장이동(연결.방주인 ? 0 : -1, 청록, 적색);
    }

    void 연습전시작(bool 디버그)
    {
        if (연결 != null || 연결시도 != null) return;
        var 직업들 = 왕직업목록.선택;
        var 상대 = 직업들[UnityEngine.Random.Range(0, 직업들.Length)];
        전장이동(0, (고른직업, 장착구성), (상대, 왕직업목록.기본장착), 디버그연습전: 디버그);
    }

    void 전장이동(int 팀, (왕직업 직업, int 장착) 청록, (왕직업 직업, int 장착) 적색, bool 디버그연습전 = false, bool AI상대 = false)
    {
        if (이동중) return;
        이동중 = true;
        전장입장.대기 = new 전장입장
        {
            연결 = 연결, 청록직업 = 청록.직업, 적색직업 = 적색.직업,
            청록장착 = 청록.장착, 적색장착 = 적색.장착, 내팀 = 팀,
            디버그연습전 = 디버그연습전 && 연결 == null,
            닉네임들 = (string[])참가이름.Clone(), 색들 = (int[])참가색.Clone(), AI상대 = AI상대,
            자원생성률 = 방설정값("resource-scale", 100),
            회관체력률 = 방설정값("hall-scale", 100),
            보호시간 = 방설정값("peace-time", 0) * 60,
            지도크기 = 방설정값("map-scale", 100)
        };
        연결 = null;
        SceneManager.LoadScene("Main");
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
            타이틀문장.transform.position = 타이틀카메라.ViewportToWorldPoint(new Vector3(.75f + 아바타옆이동, .47f, 10));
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
                참가이름[연결.방주인 ? 0 : 1] = 닉네임;
                로비상태전송 = 연결.방주인;
                로비표시();
            }
        }
        catch (Exception 오류)
        {
            if (시도.IsCancellationRequested) return;
            Debug.LogWarning($"방 연결 실패 ({오류.GetType().Name})");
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
            if (원인 is InvalidOperationException { Message: "상대와 게임 버전이 다릅니다." }) return 원인.Message;
        }
        return "온라인 방에 연결할 수 없습니다. 네트워크를 확인하고 다시 시도해 주세요.";
    }

    void 방취소(string 문장)
    {
        if (연결?.방주인 == true) 참가코드.text = "";
        연결정리();
        준비전달대기 = 내준비 = 상대준비 = 로비상태전송 = false;
        Array.Clear(참가준비, 0, 참가준비.Length);
        Array.Clear(참가이름, 0, 참가이름.Length);
        참가색[0] = 0; 참가색[1] = 1;
        마지막게스트 = null;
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

