using System;
using UnityEngine;

[Serializable]
public struct 전장지도설정
{
    public int 너비, 원천수, 시드, 시련수;

    public static 전장지도설정 기본 => 제한(전장규칙.기본지도너비, 120, 새시드(), 4);
    public static int 새시드() => Guid.NewGuid().GetHashCode();
    public static int 최대원천수(int 너비) => Mathf.Min(전장규칙.최대자원원천개수, 너비 * 너비 / 125 + 12);
    public static int 최대시련수(int 너비) => Mathf.Min(전장규칙.시련제한, 너비 / 22);

    public static 전장지도설정 제한(int 너비, int 원천수, int 시드, int 시련수)
    {
        너비 = Mathf.Clamp(너비, 전장규칙.최소지도너비, 전장규칙.최대지도너비);
        return new 전장지도설정
        {
            너비 = 너비, 원천수 = Mathf.Clamp(원천수, 24, 최대원천수(너비)),
            시드 = 시드, 시련수 = Mathf.Clamp(시련수, 0, 최대시련수(너비))
        };
    }

    public bool 유효 => 너비 is >= 전장규칙.최소지도너비 and <= 전장규칙.최대지도너비
        && 원천수 >= 24 && 원천수 <= 최대원천수(너비) && 시련수 >= 0 && 시련수 <= 최대시련수(너비);

    public string 부호 => FormattableString.Invariant($"{너비},{원천수},{시드},{시련수}");

    public static bool 읽기(string[] 값, int 시작, out 전장지도설정 설정)
    {
        설정 = default;
        return 값.Length >= 시작 + 4 && int.TryParse(값[시작], out 설정.너비)
            && int.TryParse(값[시작 + 1], out 설정.원천수) && int.TryParse(값[시작 + 2], out 설정.시드)
            && int.TryParse(값[시작 + 3], out 설정.시련수) && 설정.유효;
    }
}

[Serializable]
public struct 전장지도배치설정
{
    [Range(0, 8)] public int 자원중앙가중치, 시련중앙가중치;
    [Range(2, 4)] public int 자원간격;
    [Range(2, 6)] public int 자원과시련간격;
    [Range(6, 12)] public int 시련간격;
    [Range(18, 32)] public int 회관간격;

    public static 전장지도배치설정 기본 => new()
    {
        자원중앙가중치 = 3, 시련중앙가중치 = 6, 자원간격 = 3,
        자원과시련간격 = 4, 시련간격 = 10, 회관간격 = 24
    };

    public 전장지도배치설정 제한() => new()
    {
        자원중앙가중치 = Mathf.Clamp(자원중앙가중치, 0, 8), 시련중앙가중치 = Mathf.Clamp(시련중앙가중치, 0, 8),
        자원간격 = Mathf.Clamp(자원간격, 2, 4), 자원과시련간격 = Mathf.Clamp(자원과시련간격, 2, 6),
        시련간격 = Mathf.Clamp(시련간격, 6, 12), 회관간격 = Mathf.Clamp(회관간격, 18, 32)
    };
}

// 서로 다른 스트림과 플랫폼에서 항상 같은 정수 연산을 사용한다.
internal struct 지도난수
{
    uint 상태;

    public 지도난수(int 시드, uint 스트림) => 상태 = unchecked((uint)시드 + 스트림 * 0x9e3779b9u);

    public uint 다음()
    {
        unchecked
        {
            uint 값 = 상태 += 0x9e3779b9u;
            값 = (값 ^ (값 >> 16)) * 0x21f0aaadu;
            값 = (값 ^ (값 >> 15)) * 0x735a2d97u;
            return 값 ^ (값 >> 15);
        }
    }

    public int 범위(int 수) => (int)(((ulong)다음() * (uint)수) >> 32);

    public void 섞기<T>(T[] 값들)
    {
        for (int i = 값들.Length - 1; i > 0; i--)
        {
            int j = 범위(i + 1);
            (값들[i], 값들[j]) = (값들[j], 값들[i]);
        }
    }
}
