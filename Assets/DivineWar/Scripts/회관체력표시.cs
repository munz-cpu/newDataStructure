using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Image = UnityEngine.UI.Image;
using Slider = UnityEngine.UI.Slider;

internal sealed class 회관체력표시
{
    static readonly Color32 트랙색 = new(29, 22, 19, 255);
    static readonly Color32 아군색 = new(207, 159, 90, 255);
    static readonly Color32 적군색 = new(204, 104, 86, 255);
    static readonly Color32 글자색 = new(250, 239, 217, 255);
    static readonly Color32 미탐사색 = new(191, 178, 158, 255);

    readonly Slider 아군, 적군;
    readonly TMP_Text 아군글, 적군글;

    public 회관체력표시(RectTransform 부모, Sprite 테두리, TMP_Text 아군글,
        TMP_Text 적군글, TMP_Text 시계)
    {
        this.아군글 = 아군글;
        this.적군글 = 적군글;

        var 줄 = new GameObject("마을회관 체력 HUD", typeof(RectTransform)).GetComponent<RectTransform>();
        줄.SetParent(부모, false);
        줄.anchorMin = 줄.anchorMax = new Vector2(.5f, 1);
        줄.pivot = new Vector2(.5f, 1);
        줄.anchoredPosition = new Vector2(0, -12);
        줄.sizeDelta = new Vector2(840, 44);

        아군 = 막대(줄, "아군 회관 슬라이더", new Vector2(0, 0), new Vector2(.5f, 1),
            Vector2.zero, new Vector2(-47, 0), 테두리, 아군색, Slider.Direction.LeftToRight, 아군글);
        적군 = 막대(줄, "적 회관 슬라이더", new Vector2(.5f, 0), Vector2.one,
            new Vector2(47, 0), Vector2.zero, 테두리, 적군색, Slider.Direction.RightToLeft, 적군글);

        var 시간틀 = 이미지(줄, "경기 시간 테두리", Color.white, 테두리);
        배치(시간틀.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(-42, 0), new Vector2(42, 0));
        문구배치(시계, 시간틀.rectTransform, 24);
    }

    public void 갱신(전장대상 아군회관, 전장대상 적회관, bool 적발견, int 아군피해감소율)
    {
        아군.SetValueWithoutNotify(비율(아군회관));
        아군글.color = 아군피해감소율 > 0 ? new Color(.66f, .93f, 1f) : 글자색;
        아군글.SetText(아군피해감소율 > 0 ? "아군 회관   {0:0} / {1:0}  ·  피해 감소 {2:0}%" : "아군 회관   {0:0} / {1:0}",
            Mathf.Ceil(아군회관.체력), Mathf.Ceil(아군회관.최대체력), 아군피해감소율);

        적군.SetValueWithoutNotify(적발견 ? 비율(적회관) : 0);
        적군글.color = 적발견 ? 글자색 : 미탐사색;
        if (적발견)
            적군글.SetText("적 회관   {0:0} / {1:0}", Mathf.Ceil(적회관.체력), Mathf.Ceil(적회관.최대체력));
        else
            적군글.SetText("적 회관 미탐사");
    }

    static float 비율(전장대상 회관) => 회관.최대체력 > 0 ? 회관.체력 / 회관.최대체력 : 0;

    static Slider 막대(RectTransform 부모, string 이름, Vector2 왼쪽앵커, Vector2 오른쪽앵커,
        Vector2 왼쪽여백, Vector2 오른쪽여백, Sprite 테두리, Color 색, Slider.Direction 방향, TMP_Text 글)
    {
        var 틀 = 이미지(부모, 이름, Color.white, 테두리);
        배치(틀.rectTransform, 왼쪽앵커, 오른쪽앵커, 왼쪽여백, 오른쪽여백);

        var 트랙 = 이미지(틀.rectTransform, "체력 트랙", 트랙색);
        배치(트랙.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 7), new Vector2(-8, -7));
        var 채움 = 이미지(트랙.rectTransform, "현재 체력", Color.Lerp(트랙색, 색, .62f));
        배치(채움.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var 밝은면 = 이미지(채움.rectTransform, "윗면", 색);
        배치(밝은면.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(0, -4), Vector2.zero);

        var 슬라이더 = 틀.gameObject.AddComponent<Slider>();
        슬라이더.interactable = false;
        슬라이더.navigation = new Navigation { mode = Navigation.Mode.None };
        슬라이더.direction = 방향;
        슬라이더.fillRect = 채움.rectTransform;
        문구배치(글, 틀.rectTransform, 17);
        return 슬라이더;
    }

    static Image 이미지(Transform 부모, string 이름, Color 색, Sprite 그림 = null)
    {
        var 이미지 = new GameObject(이름, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        이미지.transform.SetParent(부모, false);
        이미지.raycastTarget = false;
        이미지.color = 색;
        이미지.sprite = 그림;
        if (그림 != null && 그림.border != Vector4.zero)
        {
            이미지.type = Image.Type.Sliced;
            이미지.pixelsPerUnitMultiplier = 1.5f;
        }
        return 이미지;
    }

    static void 문구배치(TMP_Text 글, RectTransform 부모, float 크기)
    {
        var 영역 = 글.rectTransform;
        영역.SetParent(부모, false);
        배치(영역, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-8, 0));
        글.raycastTarget = false;
        글.alignment = TextAlignmentOptions.Center;
        글.fontSize = 크기;
        글.color = 글자색;
        글.gameObject.SetActive(true);
    }

    static void 배치(RectTransform 영역, Vector2 왼쪽앵커, Vector2 오른쪽앵커, Vector2 왼쪽여백, Vector2 오른쪽여백)
    {
        영역.anchorMin = 왼쪽앵커;
        영역.anchorMax = 오른쪽앵커;
        영역.offsetMin = 왼쪽여백;
        영역.offsetMax = 오른쪽여백;
    }
}

internal sealed class 다인회관체력표시
{
    struct 회관칸
    {
        public readonly int 팀;
        public readonly Label 이름, 체력;
        public readonly VisualElement 채움;
        public int 표시체력, 표시최대;

        public 회관칸(VisualElement 틀, int 팀)
        {
            this.팀 = 팀;
            이름 = 틀.Q<Label>(className: "hall-health-team");
            체력 = 틀.Q<Label>(className: "hall-health-value");
            채움 = 틀.Q(className: "hall-health-fill");
            표시체력 = 표시최대 = int.MinValue;
        }
    }

    readonly 회관칸[] 회관들;
    readonly Label 시계;
    readonly int 내팀;
    readonly Func<전장대상, bool> 발견;
    int 표시시간 = -1, 표시피해감소 = -1;

    public 다인회관체력표시(VisualElement 뿌리, 전장상태 상태, int 내팀, Func<int, Color> 팀색, Func<전장대상, bool> 발견)
    {
        this.내팀 = 내팀;
        this.발견 = 발견;
        var 줄 = 뿌리.Q("multiplayer-hall-health");
        시계 = 줄.Q<Label>("hall-health-clock");
        회관들 = new 회관칸[상태.진영들.Length];
        for (int i = 0; i < 전장규칙.최대진영수; i++)
        {
            var 틀 = 줄.Q($"hall-health-{i}");
            틀.style.display = i < 회관들.Length ? DisplayStyle.Flex : DisplayStyle.None;
            if (i >= 회관들.Length) continue;
            int 팀 = i == 0 ? 내팀 : i <= 내팀 ? i - 1 : i;
            var 칸 = 회관들[i] = new 회관칸(틀, 팀);
            string 이름 = 팀 < (상태.플레이어이름?.Length ?? 0) ? 상태.플레이어이름[팀] : null;
            칸.이름.enableRichText = false;
            칸.이름.text = 팀 == 내팀 ? "내 회관" : string.IsNullOrWhiteSpace(이름) ? $"진영 {팀 + 1}" : 이름;
            칸.이름.tooltip = 칸.이름.text;
            var 색 = 팀색(팀);
            칸.이름.style.color = 색;
            칸.채움.style.backgroundColor = Color.Lerp(new Color32(29, 22, 19, 255), 색, .55f);
        }
        줄.style.display = DisplayStyle.Flex;
    }

    public void 갱신(전장상태 상태, int 흐른초, int 피해감소율)
    {
        if (표시시간 != 흐른초)
        {
            표시시간 = 흐른초;
            시계.text = $"{흐른초 / 60:00}:{흐른초 % 60:00}";
        }
        if (표시피해감소 != 피해감소율)
        {
            표시피해감소 = 피해감소율;
            회관들[0].이름.text = 피해감소율 > 0 ? $"내 회관 · 보호 {피해감소율}%" : "내 회관";
        }
        for (int i = 0; i < 회관들.Length; i++)
        {
            ref var 칸 = ref 회관들[i];
            var 회관 = 상태.대상들[전장규칙.회관번호(칸.팀)];
            bool 생존 = 회관 is { 생존: true };
            bool 확인 = 생존 && (칸.팀 == 내팀 || 발견(회관));
            int 체력 = 확인 ? Mathf.CeilToInt(회관.체력) : 생존 ? -1 : -2;
            int 최대 = 확인 ? Mathf.CeilToInt(회관.최대체력) : 0;
            if (칸.표시체력 == 체력 && 칸.표시최대 == 최대) continue;
            칸.표시체력 = 체력;
            칸.표시최대 = 최대;
            float 비율 = 최대 > 0 ? Mathf.Clamp01((float)체력 / 최대) : 0;
            칸.채움.style.width = Length.Percent(비율 * 100);
            칸.체력.text = 확인 ? $"{체력} / {최대}" : 생존 ? "미탐사" : "탈락";
        }
    }
}
