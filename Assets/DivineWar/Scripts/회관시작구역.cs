using System;
using System.Collections.Generic;

internal sealed class 회관시작구역
{
    readonly 전장지도 지도;
    readonly int[] 중심들 = new int[4];
    readonly bool[] 보호칸;
    public readonly 자원원천[] 시작자원들 = new 자원원천[8];

    public 회관시작구역(전장지도 지도)
    {
        this.지도 = 지도;
        보호칸 = new bool[지도.지형.Length];
        for (int i = 0; i < 중심들.Length; i++)
        {
            int x = 지도.너비 * ((i & 1) == 0 ? 1 : 3) / 4;
            int y = 지도.높이 * ((i & 2) == 0 ? 7 : 18) / 25;
            중심들[i] = 지도.번호(x, y);
            시작자원들[2 * i] = new(지도.번호(x - 6, y), 자원원천종류.단일나무);
            시작자원들[2 * i + 1] = new(지도.번호(x + 6, y), 자원원천종류.단일바위);
            for (int dy = -7; dy <= 7; dy++)
            for (int dx = -8; dx <= 8; dx++)
                보호칸[지도.번호(x + dx, y + dy)] = true;
        }
    }

    public bool 보호됨(int 칸) => 칸 >= 0 && 보호칸[칸];
    public int 중심(int 번호) => 중심들[번호];

    public void 해안완충반영()
    {
        const int 가로반경 = 12, 세로반경 = 11;
        foreach (int 중심 in 중심들)
        {
            bool 바다와겹침 = false;
            for (int y = -7; y <= 7; y++)
            for (int x = -8; x <= 8; x++)
                바다와겹침 |= 지도.바다(지도.이동(중심, x, y));
            if (!바다와겹침) continue;

            // 시작 공간이 해안에 걸리면 사각형 가장자리가 드러나지 않도록 둥근 여유 지대를 만든다.
            for (int y = -세로반경; y <= 세로반경; y++)
            for (int x = -가로반경; x <= 가로반경; x++)
            {
                if (x * x * 세로반경 * 세로반경 + y * y * 가로반경 * 가로반경 > 가로반경 * 가로반경 * 세로반경 * 세로반경) continue;
                지도.지형[지도.이동(중심, x, y)] = (byte)지형칸종류.평지;
            }
        }
    }

    public int[] 회관배치(int 인원, int 시드, int 최소간격)
    {
        if (인원 is < 2 or > 4) throw new ArgumentOutOfRangeException(nameof(인원));
        var 난수 = new 지도난수(시드, 4);
        var 구역들 = 인원 == 2 ? (난수.범위(2) == 0 ? new[] { 0, 3 } : new[] { 1, 2 }) : new[] { 0, 1, 2, 3 };
        난수.섞기(구역들);
        var 결과 = new int[인원];
        for (int 시도 = 0; 시도 < 32; 시도++)
        {
            for (int i = 0; i < 인원; i++)
                결과[i] = 지도.이동(중심들[구역들[i]], 난수.범위(5) - 2, 난수.범위(7) - 3);
            if (유효(결과, 최소간격)) return 결과;
        }

        // 작은 섬에서 남북으로 이웃한 구역은 각자 바깥쪽으로 이동해 간격을 최대화한다.
        for (int i = 0; i < 인원; i++)
            결과[i] = 지도.이동(중심들[구역들[i]], 0, (구역들[i] & 2) == 0 ? -3 : 3);
        if (유효(결과, 최소간격)) return 결과;
        throw new InvalidOperationException("마을회관의 최소 간격과 시작 공간을 확보하지 못했습니다.");
    }

    bool 유효(int[] 회관들, int 최소간격)
    {
        for (int i = 0; i < 회관들.Length; i++)
        {
            for (int j = 0; j < i; j++)
                if (지도.거리제곱(회관들[i], 회관들[j]) < 최소간격 * 최소간격) return false;
            for (int y = -3; y <= 3; y++)
            for (int x = -3; x <= 3; x++)
                if (!지도.평지(지도.이동(회관들[i], x, y))) return false;
        }
        return true;
    }
}
