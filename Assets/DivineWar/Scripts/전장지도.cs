using System;
using UnityEngine;

internal enum 지형칸종류 : byte { 평지, 바다, 해변, 수풀, 연못, 습지, 바위, 흙길, 강, 여울 }
internal enum 자원원천종류 : byte
{
    단일나무, 나무뭉치, 작은숲, 큰숲, 단일바위, 바위광맥,
    구리광석, 구리광맥, 철광석, 철광맥, 미네랄광석, 미네랄광맥
}

internal readonly struct 자원원천
{
    public readonly int 칸;
    public readonly 자원원천종류 종류;
    readonly int[] 주변칸들;
    public 자원원천(int 칸, 자원원천종류 종류, int[] 주변칸들 = null) =>
        (this.칸, this.종류, this.주변칸들) = (칸, 종류, 주변칸들);
    public int 구성칸(int 번호) => 번호 == 0 ? 칸 : 주변칸들[번호 - 1];
}

internal sealed class 전장지도
{
    public readonly 전장지도설정 설정;
    public readonly int 높이;
    public readonly byte[] 지형;
    public 자원원천[] 원천들;
    public int[] 시련들, 회관들;

    public 전장지도(전장지도설정 설정)
    {
        this.설정 = 설정;
        높이 = 전장지형.지도세로칸(설정.너비);
        지형 = new byte[설정.너비 * 높이];
    }

    public int 너비 => 설정.너비;
    public int 번호(int x, int y) => (uint)x < (uint)너비 && (uint)y < (uint)높이 ? y * 너비 + x : -1;
    public int 이동(int 칸, int x, int y) => 번호(칸 % 너비 + x, 칸 / 너비 + y);
    public Vector3Int 타일칸(int 칸, int z) => new(칸 % 너비 - 너비 / 2, 칸 / 너비 - 높이 / 2, z);
    public bool 바다(int 칸) => 칸 < 0 || 지형[칸] == (byte)지형칸종류.바다;
    // 해안 타일 네 꼭짓점은 인접한 지형 칸의 중심을 공유한다.
    public int 해안모서리(int x, int y) =>
        (바다(번호(x, y + 1)) ? 1 : 0) | (바다(번호(x + 1, y + 1)) ? 2 : 0)
        | (바다(번호(x + 1, y)) ? 4 : 0) | (바다(번호(x, y)) ? 8 : 0);
    public bool 수면(int 칸) => 칸 < 0 || 지형[칸] is
        (byte)지형칸종류.바다 or (byte)지형칸종류.강 or (byte)지형칸종류.여울;
    public int 수면모서리(int x, int y) =>
        (수면(번호(x, y + 1)) ? 1 : 0) | (수면(번호(x + 1, y + 1)) ? 2 : 0)
        | (수면(번호(x + 1, y)) ? 4 : 0) | (수면(번호(x, y)) ? 8 : 0);
    public int 여울모서리수(int x, int y) =>
        (여울인가(x, y) ? 1 : 0) + (여울인가(x + 1, y) ? 1 : 0)
        + (여울인가(x, y + 1) ? 1 : 0) + (여울인가(x + 1, y + 1) ? 1 : 0);

    bool 여울인가(int x, int y)
    {
        int 칸 = 번호(x, y);
        return 칸 >= 0 && 지형[칸] == (byte)지형칸종류.여울;
    }
    public bool 평지(int 칸) => 칸 >= 0 && 지형[칸] is (byte)지형칸종류.평지 or (byte)지형칸종류.흙길;
    public bool 자원터(int 칸) => 평지(칸) || 칸 >= 0 && 지형[칸] == (byte)지형칸종류.수풀;
    public bool 통행가능(int 칸) => 칸 >= 0 && 지형[칸] is not
        ((byte)지형칸종류.바다 or (byte)지형칸종류.연못 or (byte)지형칸종류.바위 or (byte)지형칸종류.강);

    public bool[] 연결칸들(int 출발, bool[] 점유 = null)
    {
        var 연결 = new bool[지형.Length];
        var 대기열 = new int[지형.Length];
        int 수 = 0;
        확인(출발);
        for (int i = 0; i < 수; i++)
        {
            int 칸 = 대기열[i];
            확인(이동(칸, 1, 0));
            확인(이동(칸, -1, 0));
            확인(이동(칸, 0, 1));
            확인(이동(칸, 0, -1));
        }
        return 연결;

        void 확인(int 칸)
        {
            if (!통행가능(칸) || 연결[칸] || 점유 != null && 점유[칸]) return;
            연결[칸] = true;
            대기열[수++] = 칸;
        }
    }

    public int 중앙거리(int 칸)
    {
        int x = (2 * (칸 % 너비) + 1 - 너비) * 100 / 너비;
        int y = (2 * (칸 / 너비) + 1 - 높이) * 100 / 높이;
        return x * x + y * y;
    }

    public int 거리제곱(int 첫칸, int 다음칸)
    {
        int x = 첫칸 % 너비 - 다음칸 % 너비, y = 첫칸 / 너비 - 다음칸 / 너비;
        return x * x + y * y;
    }

    public static 전장지도 생성(전장지도설정 설정, 전장지도배치설정 배치)
    {
        if (!설정.유효) throw new ArgumentException("맵 설정이 범위를 벗어났습니다.");
        배치 = 배치.제한();
        var 지도 = new 전장지도(설정);
        var 시작구역들 = new 회관시작구역(지도);
        섬지형생성.생성(지도, 시작구역들);
        var 연결 = 지도.연결칸들(시작구역들.중심(0));
        int[] 시련후보들 = 지도시련배치.배치(지도, 시작구역들, 연결, 배치);
        지도.원천들 = 지도자원배치.배치(지도, 시작구역들, 연결, 시련후보들, 배치);
        지도.시련들 = 시련후보들[..설정.시련수];
        return 지도;
    }
}
