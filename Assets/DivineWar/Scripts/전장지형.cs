using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

sealed class 전장지형 : IDisposable
{
    public enum 종류 { 수풀, 연못, 바다, 숲, 습지, 바위, 흙길, 강, 여울 }

    [Serializable]
    public struct 구역
    {
        public 종류 지형;
        public Vector2Int 왼쪽위;
        // #은 지형, .은 빈 칸. 첫 줄이 북쪽이다.
        public string[] 모양;
    }

    public const int 평지비용 = 5;
    public const int 흙길비용 = 4;
    const int 습지비용 = 8;

    // 곶은 해변을 좁게 두고, 만 안쪽에서는 흙이 육지 쪽으로 넓어진다.
    static readonly (Vector2Int 점, float 해변폭)[] 해안선 =
    {
        (new(-59, -33), 2), (new(-65, -27), 1), (new(-61, -16), 1),
        (new(-51, -4), 4), (new(-61, 12), 3), (new(-65, 26), 1),
        (new(-57, 35), 2), (new(-42, 39), 2), (new(-31, 33), 1),
        (new(-6, 35), 1), (new(4, 22), 4), (new(14, 24), 4),
        (new(25, 37), 2), (new(34, 41), 1), (new(44, 33), 1),
        (new(57, 36), 2), (new(65, 25), 1), (new(57, 15), 3),
        (new(60, 4), 1), (new(53, -4), 4), (new(55, -12), 3),
        (new(66, -21), 1), (new(63, -30), 1), (new(49, -38), 2),
        (new(38, -35), 1), (new(25, -41), 2), (new(12, -35), 2),
        (new(1, -31), 1), (new(-11, -37), 1), (new(-26, -38), 1),
        (new(-34, -27), 3), (new(-44, -33), 2)
    };

    // 양 진영에서 같은 전장을 사용하도록 배치와 변형을 칸 좌표로 결정한다.
    static readonly (Vector3Int 중심, 종류 지형, int 변형)[] 배치 =
    {
        (new(-34, -13, 0), 종류.연못, 0),
        (new(-25, 14, 0), 종류.연못, 1),
        // 해안과 연못 둑, 숲 가장자리에 이어지는 군락.
        (new(-32, 4, 0), 종류.수풀, 0),
        (new(-29, -15, 0), 종류.수풀, 2),
        (new(-21, 13, 0), 종류.수풀, 0),
        (new(-7, 4, 0), 종류.수풀, 1),
        (new(-11, -12, 0), 종류.수풀, 2)
    };

    static readonly string[][] 연못모양 =
    {
        new[] { "..####..", ".######.", "########", ".#######", "..#####.", "....##.." },
        new[] { "..###..", ".#####.", "######.", "#######", ".#####.", "..###.." }
    };
    static readonly string[][] 수풀모양 =
    {
        new[] { "...#...", "..###..", ".#####.", "####...", ".##...." },
        new[] { ".#.....", ".###...", "..####.", "...###.", ".....#." },
        new[] { ".##....", ".###...", "######.", "..####.", "....##." }
    };
    static readonly Vector3Int[] 추가수풀중심들 =
    {
        new(-53, -6, 0), new(-48, 12, 0), new(-44, -19, 0), new(-43, 24, 0),
        new(-36, -24, 0), new(-34, 18, 0), new(-31, -5, 0), new(-25, -21, 0),
        new(-23, 24, 0), new(-19, 5, 0), new(-17, -9, 0), new(-12, 13, 0),
        new(-10, -24, 0), new(-5, 18, 0), new(-48, -24, 0), new(-42, 5, 0),
        new(-30, 26, 0), new(-22, -12, 0), new(-15, 25, 0)
    };
    static readonly Vector3Int[] 방향 = { Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left };
    static readonly Vector3Int[] 흙경계방향 =
    {
        Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left,
        new(1, 1, 0), new(1, -1, 0), new(-1, -1, 0), new(-1, 1, 0)
    };

    readonly Tilemap 바닥;
    readonly Tilemap 지형맵, 해안맵;
    readonly 전장지도 절차지도;
    readonly List<UnityEngine.Object> 그래픽 = new();
    readonly Dictionary<Vector3Int, 종류> 지형칸 = new();
    readonly HashSet<Vector3Int> 숲은신칸 = new();
    readonly List<(Vector3Int 칸, Rect 범위, float 알파)> 수풀그림들 = new();
    bool 수풀페이드중;
    readonly HashSet<Vector3Int> 해변칸 = new();
    readonly List<(Vector3Int 칸, TileBase 원본)> 잔디경계원본 = new();
    readonly Dictionary<Vector3Int, List<Bounds>> 채집물충돌 = new();
    readonly Dictionary<Vector2, Bounds> 채집물범위 = new();
    readonly 전장시야[] 진영시야들 = new 전장시야[전장규칙.최대진영수];
    internal 자원지점[] 자원들 { get; }
    internal BoundsInt 칸범위 { get; }
    internal static int 지도세로칸(int 가로칸) => Mathf.RoundToInt(88f * 가로칸 / 전장규칙.기본지도너비);

    public 전장지형(Tilemap 바닥, Tilemap 장애물, Tilemap 지형맵, TileBase[] 해변타일, TileBase[] 흙타일,
        자원지점[] 자원들, 구역[] 전술구역, bool 그래픽표시 = true, SpriteRenderer 숲나무프리팹 = null)
        : this(바닥, 장애물, 지형맵, 해변타일, 흙타일, 자원들, 전술구역, 그래픽표시, 숲나무프리팹, 0, null) { }

    public 전장지형(Tilemap 바닥, Tilemap 장애물, Tilemap 지형맵, TileBase[] 해변타일, TileBase[] 흙타일,
        자원지점[] 자원들, 구역[] 전술구역, bool 그래픽표시, SpriteRenderer 숲나무프리팹, int 시드, Tilemap 해안맵)
        : this(바닥, 장애물, 지형맵, 해변타일, 흙타일, 자원들, 전술구역, 그래픽표시, 숲나무프리팹,
            시드, 해안맵, 전장규칙.기본지도너비, null) { }

    public 전장지형(Tilemap 바닥, Tilemap 장애물, Tilemap 지형맵, TileBase[] 해변타일, TileBase[] 흙타일,
        자원지점[] 자원들, 구역[] 전술구역, bool 그래픽표시, SpriteRenderer 숲나무프리팹, int 시드,
        Tilemap 해안맵, int 지도크기, Transform[] 시작지점들)
        : this(바닥, 장애물, 지형맵, 해변타일, 흙타일, 자원들, 전술구역, 그래픽표시, 숲나무프리팹,
            시드, 해안맵, 지도크기, 시작지점들, 0) { }

    public 전장지형(Tilemap 바닥, Tilemap 장애물, Tilemap 지형맵, TileBase[] 해변타일, TileBase[] 흙타일,
        자원지점[] 자원들, 구역[] 전술구역, bool 그래픽표시, SpriteRenderer 숲나무프리팹, int 시드,
        Tilemap 해안맵, int 지도크기, Transform[] 시작지점들, int 자원원천개수)
    {
        this.바닥 = 바닥;
        this.지형맵 = 지형맵;
        this.해안맵 = 해안맵;
        var 난수 = 시드 == 0 ? null : new System.Random(시드);
        int 가로칸 = Mathf.Clamp(지도크기, 전장규칙.최소지도너비, 전장규칙.최대지도너비);
        float 크기 = 가로칸 / (float)전장규칙.기본지도너비;
        var 원래구역 = 바닥.cellBounds;
        int 세로칸 = 지도세로칸(가로칸);
        var 넓힌구역 = new BoundsInt(-가로칸 / 2, -세로칸 / 2, 원래구역.zMin, 가로칸, 세로칸, 원래구역.size.z);
        칸범위 = 넓힌구역;
        var 해안 = 난수 == null ? 해안선 : 해안생성(난수, 크기, 자원들, 시작지점들);
        if (난수 != null && 크기 != 1f)
        {
            var 중심 = 바닥.CellToWorld(Vector3Int.zero);
            foreach (var 지점 in 자원들) 지점.오브젝트.position = 지형위치조정(지점.위치);
            if (시작지점들 != null)
                foreach (var 지점 in 시작지점들) 지점.position = 지형위치조정(지점.position);

            Vector3 지형위치조정(Vector3 위치) => new(
                중심.x + (위치.x - 중심.x) * 크기, 중심.y + (위치.y - 중심.y) * 크기, 위치.z);
        }
        var 기본바닥 = Array.Find(바닥.GetTilesBlock(원래구역), 타일 => 타일 != null);
        var 바닥좌표 = new List<Vector3Int>();
        var 바닥타일 = new List<TileBase>();
        var 얕은바다 = new HashSet<Vector3Int>();
        var 해안모양 = new Dictionary<Vector3Int, int>();
        foreach (var 칸 in 넓힌구역.allPositionsWithin)
        {
            bool 육지 = 육지인가(칸, 해안);
            float 거리제곱 = 해안거리제곱(칸, 해안, out float 해변폭);
            if (그래픽표시 && 거리제곱 <= 1f)
            {
                int x = 칸.x * 2, y = 칸.y * 2;
                int 물모서리 = (육지인가(x, y + 2, 해안) ? 0 : 1)
                    | (육지인가(x + 2, y + 2, 해안) ? 0 : 2)
                    | (육지인가(x + 2, y, 해안) ? 0 : 4)
                    | (육지인가(x, y, 해안) ? 0 : 8);
                if (물모서리 is > 0 and < 15) 해안모양.Add(칸, 물모서리);
            }
            if (!육지)
            {
                지형칸.Add(칸, 종류.바다);
                if (거리제곱 < 2.4f * 2.4f) 얕은바다.Add(칸);
            }
            bool 해변 = 육지 && 거리제곱 < 해변폭 * 해변폭;
            if (해변) 해변칸.Add(칸);
            // 물가 스프라이트의 투명한 부분에도 해변 흙이 이어지게 한다.
            if (해변타일 is { Length: > 0 } && (해변 || (!육지 && 거리제곱 <= 1f)))
            {
                바닥좌표.Add(칸);
                바닥타일.Add(해변타일[무늬번호(칸) % 해변타일.Length]);
                continue;
            }
            if (원래구역.Contains(칸)) continue;
            // 가장자리에 맞닿은 바닥 무늬를 모서리까지 이어 붙인다.
            var 원본칸 = new Vector3Int(
                대칭좌표(칸.x, 원래구역.xMin, 원래구역.xMax),
                대칭좌표(칸.y, 원래구역.yMin, 원래구역.yMax),
                칸.z);
            바닥좌표.Add(칸);
            바닥타일.Add(바닥.GetTile(원본칸) ?? 기본바닥);
        }
        바닥.SetTiles(바닥좌표.ToArray(), 바닥타일.ToArray());

        var 자원칸 = new HashSet<Vector3Int>();
        foreach (var 지점 in 자원들)
        {
            var 칸 = 바닥.WorldToCell(지점.위치);
            자원칸.Add(칸);
            if (지점.재화번호 is >= 1 and <= 4) 채집물충돌추가(지점, 자원칸);
        }

        var 예약칸 = new HashSet<Vector3Int>(자원칸);
        if (난수 != null && 시작지점들 != null)
            foreach (var 지점 in 시작지점들)
            {
                var 중심 = 바닥.WorldToCell(지점.position);
                for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                    예약칸.Add(중심 + new Vector3Int(x, y, 0));
            }
        if (난수 != null) 강배치(넓힌구역, 장애물, 예약칸, 난수);
        bool 지형빈칸(Vector3Int 칸) => 넓힌구역.Contains(칸) && !장애물.HasTile(칸)
            && !예약칸.Contains(칸) && !지형칸.ContainsKey(칸);
        foreach (var (기준위치, 지형, 기본변형) in 배치)
        {
            var 모양들 = 지형 == 종류.연못 ? 연못모양 : 수풀모양;
            var 모양 = 모양들[난수?.Next(모양들.Length) ?? 기본변형];
            if (난수 == null)
            {
                for (int 회전 = 0; 회전 < 2; 회전++)
                {
                    var 연결 = 연결지형칸(기준위치, 모양, 회전 == 1, 지형빈칸);
                    if (연결 != null) foreach (var 칸 in 연결) 지형칸.Add(칸, 지형);
                }
                continue;
            }
            for (int 시도 = 0; 시도 < 48; 시도++)
            {
                int x = 난수.Next(6, Mathf.Max(7, Mathf.FloorToInt(28 * 크기)));
                int y = 난수.Next(-Mathf.FloorToInt(16 * 크기), Mathf.FloorToInt(16 * 크기) + 1);
                var 중심 = new Vector3Int(기준위치.x % 2 == 0 ? x : -x, y, 넓힌구역.zMin);
                var 연결 = 연결지형칸(중심, 모양, 난수.Next(2) == 0,
                    칸 => 지형빈칸(칸) && !해변칸.Contains(칸));
                if (연결 == null || 연결.Count < 8) continue;
                foreach (var 칸 in 연결) 지형칸.Add(칸, 지형);
                break;
            }
        }

        var 숲칸들 = new List<(Vector3Int 칸, float 앞정도)>();
        bool 전술구역빈칸(Vector3Int 칸) => 지형빈칸(칸) && !해변칸.Contains(칸);
        if (전술구역 != null)
        {
            foreach (var 구역 in 전술구역)
            {
                var 왼쪽위 = 난수 == null ? 구역.왼쪽위 :
                    전술구역위치(구역, 크기, 원래구역.zMin, 난수, 전술구역빈칸);
                for (int y = 0; y < 구역.모양.Length; y++)
                for (int x = 0; x < 구역.모양[y].Length; x++)
                {
                    if (구역.모양[y][x] != '#') continue;
                    var 칸 = new Vector3Int(왼쪽위.x + x, 왼쪽위.y - y, 원래구역.zMin);
                    if (!바닥.HasTile(칸) || !전술구역빈칸(칸)) continue;
                    지형칸.Add(칸, 구역.지형);
                    if (구역.지형 == 종류.숲)
                        숲칸들.Add((칸, y / (float)Mathf.Max(1, 구역.모양.Length - 1)));
                }
            }
        }

        if (흙타일 is { Length: > 0 })
        {
            var 흙무늬 = new HashSet<TileBase>(흙타일);
            foreach (var 칸 in 원래구역.allPositionsWithin)
                if (!해변칸.Contains(칸) && !장애물.HasTile(칸) && 흙무늬.Contains(바닥.GetTile(칸)))
                    지형칸.TryAdd(칸, 종류.흙길);
        }

        // Reserve the existing terrain and the approach around each resource before adding mirrored brush.
        var 자원주변 = new HashSet<Vector3Int>();
        foreach (var 자원 in 자원칸)
            foreach (var 주변 in 흙경계방향) 자원주변.Add(자원 + 주변);
        bool 수풀빈칸(Vector3Int 칸) => 지형빈칸(칸) && !해변칸.Contains(칸) && !자원주변.Contains(칸);
        bool 대칭수풀빈칸(Vector3Int 칸) => 칸.x < 0 && 수풀빈칸(칸) && 수풀빈칸(반대칸(칸));
        for (int i = 0; i < 추가수풀중심들.Length; i++)
        {
            var 기준 = 추가수풀중심들[i];
            var 중심 = 기준;
            if (난수 != null)
                중심 = new Vector3Int(-난수.Next(5, Mathf.Max(6, Mathf.FloorToInt(30 * 크기))),
                    난수.Next(-Mathf.FloorToInt(18 * 크기), Mathf.FloorToInt(18 * 크기) + 1), 기준.z);
            var 모양 = 수풀모양[난수?.Next(수풀모양.Length) ?? i % 수풀모양.Length];
            var 연결 = 연결지형칸(중심, 모양, false, 대칭수풀빈칸);
            if (연결 == null && 중심 != 기준) 연결 = 연결지형칸(기준, 모양, false, 대칭수풀빈칸);
            if (연결 == null) continue;
            foreach (var 칸 in 연결)
            {
                지형칸.Add(칸, 종류.수풀);
                지형칸.Add(반대칸(칸), 종류.수풀);
            }
        }

        if (자원원천개수 > 0)
        {
            int 목표나무수 = Mathf.Max(0, 자원원천개수 - 자원들.Length);
            숲나무수조절(숲칸들, 목표나무수, 넓힌구역,
                칸 => 전술구역빈칸(칸) && !자원주변.Contains(칸), new System.Random(시드));
        }

        // 씬에 배치된 자원 번호를 유지하고, 숲 나무는 구역의 칸 순서대로 이어 붙인다.
        this.자원들 = new 자원지점[자원들.Length + 숲칸들.Count];
        Array.Copy(자원들, this.자원들, 자원들.Length);
        for (int i = 0; i < 숲칸들.Count; i++)
        {
            var (칸, 앞정도) = 숲칸들[i];
            int 무늬 = 무늬번호(칸);
            var 위치 = 지형맵.GetCellCenterWorld(칸)
                + new Vector3((무늬 & 1) == 0 ? -.12f : .12f, (무늬 & 2) == 0 ? -.28f : -.16f, 0);
            this.자원들[자원들.Length + i] = new 자원지점
            {
                재화번호 = 0,
                숲나무 = true,
                숲위치 = 위치,
                오브젝트 = 그래픽표시 && 숲나무프리팹 != null ? 숲나무배치(숲나무프리팹, 위치, 앞정도) : null
            };
        }
        if (!그래픽표시) return;
        지형그리기(원래구역, 넓힌구역, 흙타일, 숲나무프리팹, 얕은바다, 해안모양);
    }

    internal 전장지형(Tilemap 바닥, Tilemap 지형맵, Tilemap 해안맵, TileBase[] 해변타일, TileBase[] 흙타일,
        자원지점[] 자원원본, SpriteRenderer 자원프리팹, 전장지도 지도, bool 그래픽표시)
    {
        this.바닥 = 바닥;
        this.지형맵 = 지형맵;
        this.해안맵 = 해안맵;
        var 원래구역 = 바닥.cellBounds;
        절차지도 = 지도;
        if (그래픽표시)
        {
            var 고정흙길 = 바닥.transform.Find("흙길 가장자리");
            var 고정연못 = 바닥.layoutGrid?.transform.parent?.Find("물");
            if (고정흙길 != null) 고정흙길.gameObject.SetActive(false);
            if (고정연못 != null) 고정연못.gameObject.SetActive(false);
        }
        칸범위 = new BoundsInt(-지도.너비 / 2, -지도.높이 / 2, 원래구역.zMin, 지도.너비, 지도.높이, 1);
        var 잔디종류 = new Dictionary<TileBase, int>();
        foreach (var 타일 in 바닥.GetTilesBlock(원래구역))
        {
            if (타일 == null || Array.IndexOf(흙타일, 타일) >= 0 || Array.IndexOf(해변타일, 타일) >= 0) continue;
            잔디종류.TryGetValue(타일, out int 채움수);
            잔디종류[타일] = 채움수 + 1;
        }
        TileBase 잔디 = null;
        int 최다 = 0;
        foreach (var (타일, 수) in 잔디종류)
            if (수 > 최다) (잔디, 최다) = (타일, 수);
        if (잔디 == null) throw new InvalidOperationException("전장 바닥 타일이 필요합니다.");

        var 바닥값 = new TileBase[지도.지형.Length];
        for (int i = 0; i < 지도.지형.Length; i++)
        {
            var 칸 = 지도.타일칸(i, 칸범위.zMin);
            var 값 = (지형칸종류)지도.지형[i];
            바닥값[i] = 값 == 지형칸종류.해변 && 해변타일.Length > 0 ? 해변타일[무늬번호(칸) % 해변타일.Length]
                : 값 == 지형칸종류.흙길 && 흙타일.Length > 0 ? 흙타일[무늬번호(칸) % 흙타일.Length] : 잔디;
            switch (값)
            {
                case 지형칸종류.해변: 해변칸.Add(칸); break;
                case 지형칸종류.바다: 지형칸.Add(칸, 종류.바다); break;
                case 지형칸종류.수풀: 지형칸.Add(칸, 종류.수풀); break;
                case 지형칸종류.연못: 지형칸.Add(칸, 종류.연못); break;
                case 지형칸종류.습지: 지형칸.Add(칸, 종류.습지); break;
                case 지형칸종류.바위: 지형칸.Add(칸, 종류.바위); break;
                case 지형칸종류.흙길: 지형칸.Add(칸, 종류.흙길); break;
                case 지형칸종류.강: 지형칸.Add(칸, 종류.강); break;
                case 지형칸종류.여울: 지형칸.Add(칸, 종류.여울); break;
            }
            if (그래픽표시 && 지도.수면(i) && 해변타일.Length > 0)
            {
                // 비스듬한 물가의 투명 부분 밑으로 모래가 이어진다.
                foreach (var 방향 in 흙경계방향)
                {
                    if (지도.수면(지도.이동(i, 방향.x, 방향.y))) continue;
                    바닥값[i] = 해변타일[무늬번호(칸) % 해변타일.Length];
                    break;
                }
            }
        }
        바닥.ClearAllTiles();
        바닥.SetTilesBlock(칸범위, 바닥값);
        var 원본들 = new SpriteRenderer[5];
        foreach (var 원본 in 자원원본)
        {
            if ((uint)원본.재화번호 >= 5 || 원본.오브젝트 == null) continue;
            int 재화 = 원본.재화번호;
            if (원본들[재화] == null && 원본.오브젝트.TryGetComponent<SpriteRenderer>(out var 그림)
                && 그림.sprite != null && 그림.sprite.name != "cave")
            {
                원본들[재화] = 그림;
            }
            원본.오브젝트.gameObject.SetActive(false);
        }
        var 지점들 = new List<자원지점>(지도.원천들.Length);
        foreach (var 원천 in 지도.원천들)
        {
            int 재화 = 지도자원배치.재화(원천.종류), 개수 = 지도자원배치.구성수(원천.종류);
            if (원천.종류 is 자원원천종류.작은숲 or 자원원천종류.큰숲) 숲안쪽반영(지도, 원천, 개수);
            for (int i = 0; i < 개수; i++)
            {
                int 번호 = 원천.구성칸(i);
                var 칸 = 지도.타일칸(번호, 칸범위.zMin);
                Vector3 위치 = 바닥.GetCellCenterWorld(칸);
                var 모양난수 = new 지도난수(지도.설정.시드, (uint)번호 + 16);
                var 셀 = 바닥.layoutGrid.cellSize;
                위치 += new Vector3((모양난수.범위(41) - 20) * 셀.x / 100, (모양난수.범위(41) - 20) * 셀.y / 100);
                bool 숲나무 = 재화 == 0 && 개수 > 1;
                var 지점 = new 자원지점
                {
                    재화번호 = 재화,
                    숲나무 = 숲나무, 숲위치 = 위치, 생성자원 = true
                };
                if (숲나무) 지형칸[칸] = 종류.숲;
                else
                {
                    if (지형칸.TryGetValue(칸, out var 기존) && 기존 == 종류.수풀) 지형칸.Remove(칸);
                    채집물충돌추가(위치, 위치 + new Vector3(-.39f, -.30f), 위치 + new Vector3(.39f, .30f));
                }
                if (그래픽표시 && 자원프리팹 != null)
                {
                    var 그림 = UnityEngine.Object.Instantiate(자원프리팹, 위치, Quaternion.identity, 지형맵.transform);
                    if (!숲나무 && 원본들[재화] != null)
                    {
                        그림.sprite = 원본들[재화].sprite;
                        그림.transform.localScale = 원본들[재화].transform.lossyScale;
                    }
                    그림.transform.localScale *= .85f + 모양난수.범위(31) / 100f;
                    그림.sortingOrder = 깊이순서(위치.y) - 2;
                    그림.forceRenderingOff = true;
                    지점.오브젝트 = 그림.transform;
                    그래픽.Add(그림.gameObject);
                }
                지점들.Add(지점);
            }
        }
        자원들 = 지점들.ToArray();
        if (그래픽표시) 지형그리기(칸범위, 칸범위, 흙타일, 자원프리팹, null, null);
    }

    void 숲안쪽반영(전장지도 지도, 자원원천 숲, int 나무수)
    {
        // 양쪽에서 가까운 나무가 덮는 바닥만 숲 내부로 취급한다.
        const int 거리제곱 = 6;
        var 나무칸들 = new Vector3Int[나무수];
        var 후보칸들 = new HashSet<Vector3Int>();
        for (int i = 0; i < 나무수; i++)
        {
            var 칸 = 지도.타일칸(숲.구성칸(i), 칸범위.zMin);
            나무칸들[i] = 칸;
            for (int y = -2; y <= 2; y++)
            for (int x = -2; x <= 2; x++)
            {
                if (x * x + y * y > 거리제곱) continue;
                var 후보 = 칸 + new Vector3Int(x, y, 0);
                int 번호 = 지도.번호(후보.x - 칸범위.xMin, 후보.y - 칸범위.yMin);
                if (지도.자원터(번호)) 후보칸들.Add(후보);
            }
        }

        foreach (var 칸 in 후보칸들)
            if (나무사이(칸)) 숲은신칸.Add(칸);

        bool 나무사이(Vector3Int 칸)
        {
            for (int i = 0; i < 나무칸들.Length; i++)
            {
                var 왼쪽 = 나무칸들[i] - 칸;
                if (왼쪽.sqrMagnitude is 0 or > 거리제곱) continue;
                for (int j = 0; j < i; j++)
                {
                    var 오른쪽 = 나무칸들[j] - 칸;
                    if (오른쪽.sqrMagnitude <= 거리제곱 && 왼쪽.x * 오른쪽.x + 왼쪽.y * 오른쪽.y < 0)
                        return true;
                }
            }
            return false;
        }
    }

    void 지형그리기(BoundsInt 원래구역, BoundsInt 넓힌구역, TileBase[] 흙타일, SpriteRenderer 숲나무프리팹,
        HashSet<Vector3Int> 얕은바다, Dictionary<Vector3Int, int> 해안모양)
    {
        var 바닥좌표 = new List<Vector3Int>();
        var 바닥타일 = new List<TileBase>();
        var 그림판 = Resources.Load<Texture2D>("battle-terrain");
        var 수풀 = new Tile[4];
        for (int i = 0; i < 수풀.Length; i++)
        {
            수풀[i] = 타일(그림(그림판, i * 32, 0, 32, 24, new(.5f, .45f), 22));
            수풀[i].flags &= ~TileFlags.LockColor;
            float 옆 = (i & 1) == 0 ? -.09f : .09f;
            float 위 = (i & 2) == 0 ? -.07f : .07f;
            수풀[i].transform = Matrix4x4.Translate(new Vector3(옆, 위, 0));
        }
        var 숲바닥 = new Tile[4];
        for (int i = 0; i < 숲바닥.Length; i++)
            숲바닥[i] = 타일(그림(그림판, 128 + i * 24, 0, 24, 24, new(.5f, .5f)));
        var 바위 = 타일(그림(그림판, 0, 37, 112, 83, new(.5f, .47f), 86));
        var 물가 = new Tile[16];
        var 습지 = new Tile[16];
        var 여울 = new Tile[16];
        for (int i = 0; i < 물가.Length; i++)
        {
            물가[i] = 타일(그림(그림판, i % 8 * 24, 120 + i / 8 * 24, 24, 24, new(.5f, .5f)));
            습지[i] = 타일(물가[i].sprite);
            습지[i].color = new Color(.91f, .98f, .62f);
            여울[i] = 타일(물가[i].sprite);
            여울[i].color = new Color(.78f, .98f, .87f);
        }
        var 깊은물 = 타일(물가[0].sprite);
        깊은물.color = new Color(.78f, .86f, .91f);
        var 해안그림 = Resources.Load<Texture2D>("island-shore");
        Tile[] 해안물가 = null;
        if (해안그림 != null && 해안그림.width == 192 && 해안그림.height == 192)
        {
            해안물가 = new Tile[16 * 4];
            for (int i = 0; i < 해안물가.Length; i++)
            {
                if (i % 16 == 0) continue;
                해안물가[i] = 타일(그림(해안그림, i % 8 * 24, i / 8 * 24, 24, 24, new(.5f, .5f)));
            }
        }

        var 해안좌표 = new List<Vector3Int>();
        var 해안타일 = new List<TileBase>();
        var 지형좌표 = new List<Vector3Int>(지형칸.Count);
        var 지형타일 = new List<TileBase>(지형칸.Count);
        foreach (var (칸, 지형) in 지형칸)
        {
            if (지형 == 종류.흙길
                || 절차지도 != null && 해안물가 != null && (지형 is 종류.바다 or 종류.강 or 종류.여울)) continue;
            int 무늬 = 무늬번호(칸);
            Tile 타일;
            switch (지형)
            {
                case 종류.수풀:
                    타일 = 수풀[무늬];
                    Vector2 시작 = 지형맵.CellToWorld(칸);
                    Vector2 끝 = 지형맵.CellToWorld(칸 + new Vector3Int(1, 1, 0));
                    수풀그림들.Add((칸, new Rect(시작, 끝 - 시작), 1));
                    break;
                case 종류.숲:
                    타일 = 숲바닥[무늬];
                    if (숲나무프리팹 != null)
                    {
                        바닥좌표.Add(칸);
                        바닥타일.Add(타일);
                        continue;
                    }
                    break;
                case 종류.바위: 타일 = 바위; break;
                case 종류.바다 when 해안물가 != null:
                    타일 = 해안모양.TryGetValue(칸, out int 물모서리) ? 해안물가[무늬 * 16 + 물모서리]
                        : 얕은바다.Contains(칸) ? 해안물가[15] : 깊은물;
                    break;
                default:
                    int 가장자리 = 0;
                    for (int i = 0; i < 방향.Length; i++)
                    {
                        var 이웃 = 칸 + 방향[i];
                        if (!넓힌구역.Contains(이웃)) continue;
                        bool 이어짐 = 지형칸.TryGetValue(이웃, out var 다음지형) &&
                            (지형 == 종류.습지 ? 다음지형 == 종류.습지 : 다음지형 is 종류.연못 or 종류.바다 or 종류.강 or 종류.여울);
                        if (!이어짐) 가장자리 |= 1 << i;
                    }
                    타일 = 지형 == 종류.습지 ? 습지[가장자리]
                        : 지형 == 종류.여울 ? 여울[가장자리]
                            : 가장자리 == 0 && (지형 == 종류.강 || 지형 == 종류.바다 && 얕은바다?.Contains(칸) != true)
                            ? 깊은물 : 물가[가장자리];
                    break;
            }
            if (해안맵 != null && 지형 is 종류.바다 or 종류.강 or 종류.연못 or 종류.여울 or 종류.습지)
            {
                해안좌표.Add(칸);
                해안타일.Add(타일);
            }
            else
            {
                지형좌표.Add(칸);
                지형타일.Add(타일);
            }
        }
        if (해안물가 != null && 해안모양 != null)
            foreach (var (칸, 모양) in 해안모양)
            {
                if (지형칸.TryGetValue(칸, out var 지형)
                    && 지형 != 종류.흙길 && !(해안맵 != null && 지형 == 종류.수풀)) continue;
                var 좌표 = 해안맵 != null ? 해안좌표 : 지형좌표;
                var 타일들 = 해안맵 != null ? 해안타일 : 지형타일;
                좌표.Add(칸);
                타일들.Add(해안물가[무늬번호(칸) * 16 + 모양]);
            }
        var 여울색들 = new List<(Vector3Int 칸, Color 색)>();
        if (절차지도 != null)
        {
            // 카메라가 맵 끝에 닿거나 넓은 화면을 사용할 때에도 바깥에는 바다가 이어진다.
            var 좌표 = 해안맵 != null ? 해안좌표 : 지형좌표;
            var 타일들 = 해안맵 != null ? 해안타일 : 지형타일;
            var 바다범위 = 넓힌구역;
            바다범위.min -= new Vector3Int(32, 24, 0);
            바다범위.max += new Vector3Int(32, 24, 0);
            Tile 잔물결 = null;
            if (해안물가 != null)
            {
                var 셀 = (해안맵 != null ? 해안맵 : 지형맵).layoutGrid.cellSize;
                var 반칸 = Matrix4x4.Translate(new Vector3(셀.x * .5f, 셀.y * .5f));
                foreach (var 물타일 in 해안물가)
                {
                    if (물타일 == null) continue;
                    물타일.transform = 반칸;
                    물타일.flags &= ~TileFlags.LockColor;
                }
                // 물가 아틀라스와 바탕색이 같은 잔물결 타일을 같은 원점에서 그린다.
                잔물결 = 타일(물가[0].sprite);
                잔물결.transform = 반칸;
                잔물결.flags &= ~TileFlags.LockColor;
            }
            foreach (var 칸 in 바다범위.allPositionsWithin)
            {
                Tile 물표면 = 깊은물;
                if (해안물가 != null)
                {
                    int x = 칸.x - 넓힌구역.xMin, y = 칸.y - 넓힌구역.yMin;
                    int 모양 = 절차지도.수면모서리(x, y);
                    if (모양 == 0) continue;
                    물표면 = 모양 == 15 ? 잔물결 : 해안물가[무늬번호(칸) * 16 + 모양];
                    int 여울수 = 절차지도.여울모서리수(x, y);
                    if (여울수 > 0)
                        여울색들.Add((칸, Color.Lerp(Color.white, new Color(.94f, 1f, .86f), 여울수 / 4f)));
                }
                else if (넓힌구역.Contains(칸)) continue;
                좌표.Add(칸);
                타일들.Add(물표면);
            }
        }
        foreach (var 칸 in 숲은신칸)
        {
            if (숲인가(칸)) continue;
            바닥좌표.Add(칸);
            바닥타일.Add(숲바닥[무늬번호(칸)]);
        }
        바닥.SetTiles(바닥좌표.ToArray(), 바닥타일.ToArray());
        지형맵.SetTiles(지형좌표.ToArray(), 지형타일.ToArray());
        if (해안맵 != null) 해안맵.SetTiles(해안좌표.ToArray(), 해안타일.ToArray());
        foreach (var (칸, 색) in 여울색들) (해안맵 != null ? 해안맵 : 지형맵).SetColor(칸, 색);
        if (절차지도 == null) 잔디경계반영(원래구역, 넓힌구역, 흙타일);
    }

    void 잔디경계반영(BoundsInt 원래구역, BoundsInt 넓힌구역, TileBase[] 흙타일)
    {
        if (흙타일 is not { Length: > 0 }) return;
        var 그림판 = Resources.Load<Texture2D>("grass-dirt-edges");
        const int 크기 = 24, 열 = 16, 무늬수 = 256, 잔디종류 = 3;
        if (그림판 == null || 그림판.width != 열 * 크기 || 그림판.height != 열 * 크기 * 잔디종류) return;
        var 흙무늬 = new HashSet<TileBase>(흙타일);
        var 흙칸 = new HashSet<Vector3Int>();
        foreach (var 칸 in 넓힌구역.allPositionsWithin)
            if (흙무늬.Contains(바닥.GetTile(칸))
                && (!지형칸.TryGetValue(칸, out var 지형) || 지형 is 종류.흙길 or 종류.수풀))
                흙칸.Add(칸);

        var 후보 = new HashSet<Vector3Int>();
        foreach (var 칸 in 흙칸)
            foreach (var 이웃 in 흙경계방향)
            {
                var 옆칸 = 칸 + 이웃;
                if (!원래구역.Contains(옆칸) && !흙칸.Contains(옆칸)) 후보.Add(옆칸);
            }

        var 원본경계칸 = 흙길원본경계확장(원래구역, 흙칸, 후보);
        var 경계타일 = new Tile[무늬수 * 잔디종류];
        var 좌표 = new List<Vector3Int>(후보.Count);
        var 타일들 = new List<TileBase>(후보.Count);
        foreach (var 칸 in 후보)
        {
            if (원본경계칸.Contains(칸)) continue;
            if (해변칸.Contains(칸) || 지형칸.TryGetValue(칸, out var 지형) && 지형 != 종류.수풀) continue;
            var 원본 = 바닥.GetTile(칸);
            if (원본 == null) continue;
            int 잔디 = 원본.name.StartsWith("ground_1_", StringComparison.Ordinal) ? 0
                : 원본.name.StartsWith("ground_2_", StringComparison.Ordinal) ? 1
                : 원본.name.StartsWith("ground_3_", StringComparison.Ordinal) ? 2 : -1;
            if (잔디 < 0) continue;

            int 모양 = 0;
            for (int i = 0; i < 흙경계방향.Length; i++)
                if (흙칸.Contains(칸 + 흙경계방향[i])) 모양 |= 1 << i;
            int 번호 = 잔디 * 무늬수 + 모양;
            if (경계타일[번호] == null)
                경계타일[번호] = 타일(그림(그림판, 번호 % 열 * 크기, 번호 / 열 * 크기, 크기, 크기, new(.5f, .5f)));
            잔디경계원본.Add((칸, 원본));
            좌표.Add(칸);
            타일들.Add(경계타일[번호]);
        }
        바닥.SetTiles(좌표.ToArray(), 타일들.ToArray());
    }

    HashSet<Vector3Int> 흙길원본경계확장(BoundsInt 원래구역, HashSet<Vector3Int> 흙칸, HashSet<Vector3Int> 잔디후보)
    {
        var 반영칸 = new HashSet<Vector3Int>();
        var 가장자리 = 바닥.transform.Find("흙길 가장자리")?.GetComponent<SpriteRenderer>();
        if (가장자리 == null || 가장자리.sprite == null) return 반영칸;
        var 원본 = 가장자리.sprite;
        float 픽셀밀도 = 원본.pixelsPerUnit;
        int 크기 = Mathf.RoundToInt(픽셀밀도);
        var 원본왼쪽아래 = 가장자리.transform.TransformPoint(-원본.pivot / 픽셀밀도);
        var 타일들 = new Dictionary<(Vector3Int, bool, bool), Tile>();

        foreach (var 잔디 in 잔디후보)
        {
            if (!확장바닥(잔디) || 지형맵.HasTile(잔디)) continue;
            foreach (var 이웃 in 흙경계방향)
            {
                var 흙 = 잔디 + 이웃;
                if (!흙칸.Contains(흙) || !확장바닥(흙)) continue;
                반영(잔디);
                if (!원래구역.Contains(흙) && !지형맵.HasTile(흙)) 반영(흙);
            }
        }
        return 반영칸;

        Vector3Int 원본칸(Vector3Int 칸) => new(
            대칭좌표(칸.x, 원래구역.xMin, 원래구역.xMax),
            대칭좌표(칸.y, 원래구역.yMin, 원래구역.yMax), 칸.z);

        bool 확장바닥(Vector3Int 칸)
        {
            var 타일 = 바닥.GetTile(칸);
            return 타일 != null && !해변칸.Contains(칸)
                && (!지형칸.TryGetValue(칸, out var 지형) || 지형 is 종류.흙길 or 종류.수풀)
                && 타일 == 바닥.GetTile(원본칸(칸));
        }

        void 반영(Vector3Int 칸)
        {
            if (!반영칸.Add(칸)) return;
            var 원본좌표 = 원본칸(칸);
            bool 가로반전 = 칸.x != 원본좌표.x, 세로반전 = 칸.y != 원본좌표.y;
            var 키 = (원본좌표, 가로반전, 세로반전);
            if (!타일들.TryGetValue(키, out var 경계))
            {
                var 위치 = (바닥.CellToWorld(원본좌표) - 원본왼쪽아래) * 픽셀밀도;
                int x = Mathf.RoundToInt(위치.x + 원본.rect.xMin);
                int y = Mathf.RoundToInt(위치.y + 원본.rect.yMin);
                if (x < 원본.rect.xMin || y < 원본.rect.yMin || x + 크기 > 원본.rect.xMax || y + 크기 > 원본.rect.yMax)
                {
                    반영칸.Remove(칸);
                    return;
                }
                경계 = 타일(그림(원본.texture, x, 원본.texture.height - y - 크기, 크기, 크기, new(.5f, .5f), 픽셀밀도));
                경계.transform = Matrix4x4.Scale(new Vector3(가로반전 ? -1 : 1, 세로반전 ? -1 : 1, 1));
                타일들.Add(키, 경계);
            }
            지형맵.SetTile(칸, 경계);
        }
    }

    static Vector2Int 전술구역위치(구역 구역, float 크기, int z, System.Random 난수, Func<Vector3Int, bool> 빈칸인가)
    {
        int 너비 = 0;
        foreach (var 줄 in 구역.모양) 너비 = Mathf.Max(너비, 줄.Length);
        int 높이 = 구역.모양.Length;
        int x범위 = Mathf.FloorToInt(26 * 크기), y범위 = Mathf.FloorToInt(15 * 크기);
        int 방향 = 구역.왼쪽위.x < 0 ? -1 : 1;
        for (int 시도 = 0; 시도 < 40; 시도++)
        {
            var 후보 = new Vector2Int(난수.Next(5, x범위) * 방향 - 너비 / 2,
                난수.Next(-y범위, y범위 + 1) + 높이 / 2);
            bool 가능 = true;
            for (int y = 0; y < 높이 && 가능; y++)
            for (int x = 0; x < 구역.모양[y].Length; x++)
            {
                if (구역.모양[y][x] != '#' || 빈칸인가(new Vector3Int(후보.x + x, 후보.y - y, z))) continue;
                가능 = false;
                break;
            }
            if (가능) return 후보;
        }
        return 구역.왼쪽위;
    }

    (Vector2Int 점, float 해변폭)[] 해안생성(System.Random 난수, float 크기, 자원지점[] 자원들, Transform[] 시작지점들)
    {
        const int 꼭짓점수 = 32;
        // 해안 좌표는 타일 한 칸을 두 단위로 표현한다.
        const float 가로반경 = 110, 세로반경 = 70;
        float 굴곡 = (float)난수.NextDouble() * Mathf.PI * 2;
        float 작은굴곡 = (float)난수.NextDouble() * Mathf.PI * 2;
        var 최소반경들 = new float[꼭짓점수];
        void 자리확보(Vector3 위치, float 여백)
        {
            var 칸 = 바닥.WorldToCell(위치);
            float x = (칸.x * 2 + 1) / 가로반경, y = (칸.y * 2 + 1) / 세로반경;
            float 요구반경 = Mathf.Sqrt(x * x + y * y) + 여백;
            float 각도 = Mathf.Repeat(Mathf.Atan2(y, x) / (2 * Mathf.PI), 1);
            int 방향 = Mathf.FloorToInt(각도 * 꼭짓점수);
            for (int i = -1; i <= 2; i++)
            {
                int 번호 = (방향 + i + 꼭짓점수) % 꼭짓점수;
                최소반경들[번호] = Mathf.Max(최소반경들[번호], 요구반경);
            }
        }
        foreach (var 지점 in 자원들) 자리확보(지점.위치, .12f);
        if (시작지점들 != null)
            foreach (var 지점 in 시작지점들) 자리확보(지점.position, .18f);

        var 해안 = new (Vector2Int 점, float 해변폭)[꼭짓점수];
        for (int i = 0; i < 해안.Length; i++)
        {
            float 각도 = i * 2 * Mathf.PI / 꼭짓점수;
            float 굴곡반경 = 1 + .17f * Mathf.Cos(각도 * 3 + 굴곡)
                + .09f * Mathf.Sin(각도 * 5 + 작은굴곡) + 난수.Next(-3, 4) * .01f;
            float 반경 = Mathf.Max(최소반경들[i], 굴곡반경) * 크기;
            해안[i] = (Vector2Int.RoundToInt(new Vector2(
                가로반경 * 반경 * Mathf.Cos(각도), 세로반경 * 반경 * Mathf.Sin(각도))), 난수.Next(1, 4));
        }
        return 해안;
    }

    void 강배치(BoundsInt 범위, Tilemap 장애물, HashSet<Vector3Int> 자원칸, System.Random 난수)
    {
        const int 굽이간격 = 18;
        int 위치 = 난수.Next(-7, 8);
        var 굽이들 = new int[범위.size.y / 굽이간격 + 2];
        for (int i = 0; i < 굽이들.Length; i++) 굽이들[i] = 난수.Next(-7, 8);
        int 중심(int y)
        {
            int 줄 = y - 범위.yMin;
            int 구간 = 줄 / 굽이간격, 나머지 = 줄 % 굽이간격;
            return 위치 + (굽이들[구간] * (굽이간격 - 나머지) + 굽이들[구간 + 1] * 나머지) / 굽이간격;
        }

        bool 여울가능(int y)
        {
            for (int 줄 = y - 1; 줄 <= y + 1; 줄++)
            for (int x = 중심(줄) - 5; x <= 중심(줄) + 5; x++)
            {
                var 칸 = new Vector3Int(x, 줄, 범위.zMin);
                if (!범위.Contains(칸) || 지형칸.ContainsKey(칸) || 장애물.HasTile(칸) || 자원칸.Contains(칸))
                    return false;
            }
            return true;
        }
        // 여울은 양쪽 둑까지 막힘 없는 띠를 골라 둔다.
        var 여울들 = new List<int>(3);
        int 여울간격 = Mathf.RoundToInt(범위.size.y * (17f / 88f));
        foreach (int 기준 in new[] { -여울간격, 0, 여울간격 })
        {
            var 후보들 = new List<int>();
            for (int y = Mathf.Max(범위.yMin + 1, 기준 - 6); y <= Mathf.Min(범위.yMax - 2, 기준 + 6); y++)
                if (여울가능(y)) 후보들.Add(y);
            if (후보들.Count > 0) 여울들.Add(후보들[난수.Next(후보들.Count)]);
        }
        if (여울들.Count == 0)
            for (int y = 범위.yMin + 1; y < 범위.yMax - 1; y++)
                if (여울가능(y)) { 여울들.Add(y); break; }
        if (여울들.Count == 0) return;

        for (int y = 범위.yMin; y < 범위.yMax; y++)
        {
            int x중심 = 중심(y);
            bool 여울 = 여울들.Exists(줄 => Mathf.Abs(줄 - y) <= 1);
            int 폭 = 여울 ? 1 : 2;
            for (int x = x중심 - 폭; x <= x중심 + 폭; x++)
            {
                var 칸 = new Vector3Int(x, y, 범위.zMin);
                if (!장애물.HasTile(칸) && !자원칸.Contains(칸))
                    지형칸.TryAdd(칸, 여울 ? 종류.여울 : 종류.강);
            }
        }
        // 강을 만든 뒤 둑 쪽 접근로도 연못과 숲이 덮지 않도록 예약한다.
        foreach (int 여울 in 여울들)
            for (int y = 여울 - 1; y <= 여울 + 1; y++)
            for (int x = 중심(y) - 5; x <= 중심(y) + 5; x++)
                자원칸.Add(new Vector3Int(x, y, 범위.zMin));
    }

    void 숲나무수조절(List<(Vector3Int 칸, float 앞정도)> 숲칸들, int 목표,
        BoundsInt 범위, Func<Vector3Int, bool> 빈칸, System.Random 난수)
    {
        int 기존수 = 숲칸들.Count;
        if (기존수 >= 목표)
        {
            // 각 숲에서 비슷한 비율로 남겨 지도 한쪽에 나무가 몰리는 것을 피한다.
            for (int i = 기존수 - 1; i >= 0; i--)
            {
                if ((i + 1) * 목표 / 기존수 != i * 목표 / 기존수) continue;
                지형칸.Remove(숲칸들[i].칸);
                숲칸들.RemoveAt(i);
            }
            return;
        }

        var 후보들 = new List<Vector3Int>();
        for (int y = 범위.yMin + 2; y < 범위.yMax - 2; y += 2)
        for (int x = 범위.xMin + 2; x < 범위.xMax - 2; x += 2)
        {
            var 칸 = new Vector3Int(x, y, 범위.zMin);
            if (빈칸(칸) && 바닥.HasTile(칸)) 후보들.Add(칸);
        }

        while (숲칸들.Count < 목표 && 후보들.Count > 0)
        {
            int 번호 = 난수.Next(후보들.Count);
            var 칸 = 후보들[번호];
            후보들[번호] = 후보들[^1];
            후보들.RemoveAt(후보들.Count - 1);
            지형칸.Add(칸, 종류.숲);
            숲칸들.Add((칸, .5f));
        }
    }

    // 큰 맵의 북쪽에서도 지상 스프라이트가 수풀 타일맵 위에 놓이도록 깊이 범위를 확보한다.
    internal static int 깊이순서(float y) => (int)(-y * 80) + 8000;

    Transform 숲나무배치(SpriteRenderer 프리팹, Vector3 위치, float 앞정도)
    {
        var 나무 = UnityEngine.Object.Instantiate(프리팹, 위치, Quaternion.identity, 지형맵.transform);
        나무.transform.localScale *= Mathf.Lerp(.78f, 1.04f, 앞정도);
        나무.sortingOrder = 깊이순서(위치.y) - 2;
        그래픽.Add(나무.gameObject);
        return 나무.transform;
    }

    static bool 육지인가(Vector3Int 칸, (Vector2Int 점, float 해변폭)[] 해안선) =>
        육지인가(칸.x * 2 + 1, 칸.y * 2 + 1, 해안선);

    static bool 육지인가(int x, int y, (Vector2Int 점, float 해변폭)[] 해안선)
    {
        // 칸 중심과 꼭짓점을 정수 단위로 비교해 경계 위의 칸을 물로 분류한다.
        bool 안쪽 = false;
        for (int i = 0, 이전 = 해안선.Length - 1; i < 해안선.Length; 이전 = i++)
        {
            var a = 해안선[이전].점;
            var b = 해안선[i].점;
            if ((a.y * 2 > y) == (b.y * 2 > y)) continue;
            int 높이차 = b.y - a.y;
            int 외적 = (b.x - a.x) * (y - a.y * 2) - 높이차 * (x - a.x * 2);
            if (외적 == 0) return false;
            if ((외적 > 0) == (높이차 > 0)) 안쪽 = !안쪽;
        }
        return 안쪽;
    }

    static float 해안거리제곱(Vector3Int 칸, (Vector2Int 점, float 해변폭)[] 해안선, out float 해변폭)
    {
        var 중심 = new Vector2(칸.x + .5f, 칸.y + .5f);
        float 최소거리 = float.PositiveInfinity;
        해변폭 = 0;
        for (int i = 0, 이전 = 해안선.Length - 1; i < 해안선.Length; 이전 = i++)
        {
            var 시작 = 해안선[이전];
            var 끝 = 해안선[i];
            Vector2 구간 = 끝.점 - 시작.점;
            Vector2 차이 = 중심 - (Vector2)시작.점;
            float 비율 = Mathf.Clamp01(Vector2.Dot(차이, 구간) / 구간.sqrMagnitude);
            float 거리 = (차이 - 구간 * 비율).sqrMagnitude;
            if (거리 >= 최소거리) continue;
            최소거리 = 거리;
            해변폭 = Mathf.Lerp(시작.해변폭, 끝.해변폭, 비율);
        }
        return 최소거리;
    }

    static List<Vector3Int> 연결지형칸(Vector3Int 중심, string[] 모양, bool 반전, Func<Vector3Int, bool> 빈칸)
    {
        var 후보 = new HashSet<Vector3Int>();
        for (int y = 0; y < 모양.Length; y++)
        for (int x = 0; x < 모양[y].Length; x++)
        {
            if (모양[y][x] != '#') continue;
            var 칸 = 중심 + new Vector3Int(x - 모양[y].Length / 2, 모양.Length / 2 - y, 0);
            if (반전) 칸 = 반대칸(칸);
            if (빈칸(칸)) 후보.Add(칸);
        }
        var 기준칸 = 반전 ? 반대칸(중심) : 중심;
        if (!후보.Remove(기준칸)) return null;

        // Keep only the connected patch when terrain clips the shape.
        var 연결 = new List<Vector3Int> { 기준칸 };
        for (int i = 0; i < 연결.Count; i++)
            foreach (var 방향칸 in 방향)
                if (후보.Remove(연결[i] + 방향칸)) 연결.Add(연결[i] + 방향칸);
        return 연결.Count >= 8 ? 연결 : null;
    }

    static int 대칭좌표(int 좌표, int 최소, int 최대)
    {
        if (좌표 < 최소) return Mathf.Min(최소 + (최소 - 좌표 - 1), 최대 - 1);
        if (좌표 >= 최대) return Mathf.Max(최대 - 1 - (좌표 - 최대), 최소);
        return 좌표;
    }

    static Vector3Int 반대칸(Vector3Int 칸) => new(-칸.x - 1, -칸.y - 1, 칸.z);

    static int 무늬번호(Vector3Int 칸) => (int)(칸해시(칸) & 3);

    static uint 칸해시(Vector3Int 칸)
    {
        int 해시 = unchecked(칸.x * 73856093 ^ 칸.y * 19349663);
        return unchecked((uint)(해시 ^ (해시 >> 13)));
    }

    bool 숲인가(Vector3Int 칸) => 지형칸.TryGetValue(칸, out var 지형) && 지형 == 종류.숲;

    public bool 도약이숲을가로지름(Vector2 출발, Vector2 착지)
    {
        var 시작 = 바닥.LocalToCellInterpolated(바닥.WorldToLocal(출발));
        var 끝 = 바닥.LocalToCellInterpolated(바닥.WorldToLocal(착지));
        var 이동 = 끝 - 시작;
        var 현재칸 = 바닥.WorldToCell(출발);
        var 끝칸 = 바닥.WorldToCell(착지);
        int 가로방향 = 이동.x < 0 ? -1 : 1;
        int 세로방향 = 이동.y < 0 ? -1 : 1;

        // 도약 선분이 지나는 칸을 경계에 닿는 순서대로 검사한다.
        while (현재칸 != 끝칸)
        {
            if (숲인가(현재칸)) return true;
            float 가로경계 = 현재칸.x == 끝칸.x ? float.PositiveInfinity
                : (현재칸.x + (가로방향 > 0 ? 1 : 0) - 시작.x) / 이동.x;
            float 세로경계 = 현재칸.y == 끝칸.y ? float.PositiveInfinity
                : (현재칸.y + (세로방향 > 0 ? 1 : 0) - 시작.y) / 이동.y;
            if (가로경계 < 세로경계) 현재칸.x += 가로방향;
            else if (세로경계 < 가로경계) 현재칸.y += 세로방향;
            else
            {
                if (숲인가(현재칸 + new Vector3Int(가로방향, 0, 0)) ||
                    숲인가(현재칸 + new Vector3Int(0, 세로방향, 0))) return true;
                현재칸 += new Vector3Int(가로방향, 세로방향, 0);
            }
        }
        return 숲인가(끝칸);
    }

    void 채집물충돌추가(자원지점 지점, HashSet<Vector3Int> 자원칸)
    {
        // Sprite pivot is at the base. Use the lower silhouette and leave the upper face passable.
        bool 동굴 = 지점.오브젝트.TryGetComponent<SpriteRenderer>(out var 그림) && 그림.sprite != null && 그림.sprite.name == "cave";
        var 아래 = 지점.오브젝트.TransformPoint(new Vector3(동굴 ? -1f : -.83f, -.40f));
        var 위 = 지점.오브젝트.TransformPoint(new Vector3(동굴 ? .85f : .75f, 동굴 ? .30f : .24f));
        채집물충돌추가(지점.위치, 아래, 위, 자원칸);
    }

    void 채집물충돌추가(Vector2 위치, Vector3 아래, Vector3 위, HashSet<Vector3Int> 자원칸 = null)
    {
        var 충돌 = new Bounds();
        충돌.SetMinMax(new Vector3(Mathf.Min(아래.x, 위.x), Mathf.Min(아래.y, 위.y), -.5f),
            new Vector3(Mathf.Max(아래.x, 위.x), Mathf.Max(아래.y, 위.y), .5f));
        채집물범위[위치] = 충돌;
        var 시작 = 바닥.WorldToCell(충돌.min);
        var 끝 = 바닥.WorldToCell(충돌.max);
        for (int y = 시작.y; y <= 끝.y; y++)
        for (int x = 시작.x; x <= 끝.x; x++)
        {
            var 칸 = new Vector3Int(x, y, 바닥.cellBounds.zMin);
            자원칸?.Add(칸);
            if (!채집물충돌.TryGetValue(칸, out var 범위들)) 채집물충돌[칸] = 범위들 = new List<Bounds>(1);
            범위들.Add(충돌);
        }
    }

    internal bool 채집물가장자리근처(Vector2 위치, Vector2 자원위치) =>
        채집물범위.TryGetValue(자원위치, out var 범위) && 범위.SqrDistance(위치) <= .85f * .85f;

    internal bool 채집물인접칸(Vector3Int 칸)
    {
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
            if (채집물충돌.ContainsKey(칸 + new Vector3Int(x, y, 0))) return true;
        return false;
    }

    internal bool 채집물에막힘(Vector2 위치)
    {
        if (!채집물충돌.TryGetValue(바닥.WorldToCell(위치), out var 범위들)) return false;
        foreach (var 범위 in 범위들)
            if (범위.Contains(위치)) return true;
        return false;
    }

    internal bool 채집물이동차단(Vector2 시작, Vector2 끝)
    {
        var 시작칸 = 바닥.WorldToCell(Vector2.Min(시작, 끝));
        var 끝칸 = 바닥.WorldToCell(Vector2.Max(시작, 끝));
        var 이동 = 끝 - 시작;
        if (이동 == Vector2.zero) return false;
        var 광선 = new Ray(시작, 이동);
        float 길이 = 이동.magnitude;
        for (int y = 시작칸.y; y <= 끝칸.y; y++)
        for (int x = 시작칸.x; x <= 끝칸.x; x++)
        {
            if (!채집물충돌.TryGetValue(new Vector3Int(x, y, 시작칸.z), out var 범위들)) continue;
            foreach (var 범위 in 범위들)
            {
                if (범위.Contains(시작) && !범위.Contains(끝)) continue;
                if (범위.IntersectRay(광선, out float 거리) && 거리 <= 길이) return true;
            }
        }
        return false;
    }

    public bool 차단됨(Vector3Int 칸) =>
        !칸범위.Contains(칸) || 지형칸.TryGetValue(칸, out var 지형) && 지형 is 종류.연못 or 종류.바다 or 종류.숲 or 종류.바위 or 종류.강;

    public bool 은신지형인가(Vector2 위치)
    {
        var 칸 = 바닥.WorldToCell(위치);
        return 숲은신칸.Contains(칸) || 지형칸.TryGetValue(칸, out var 지형) && 지형 is 종류.수풀 or 종류.숲;
    }

    internal 전장시야 수풀뒤시야(전장상태 상태, int 팀)
    {
        var 시야 = 진영시야들[팀];
        if (시야 == null)
        {
            var 구역 = 칸범위;
            var 아래 = 바닥.CellToWorld(구역.min);
            var 위 = 바닥.CellToWorld(구역.max);
            시야 = 진영시야들[팀] = new 전장시야(Rect.MinMaxRect(아래.x, 아래.y, 위.x, 위.y), 은신지형인가);
        }
        시야.갱신(상태, 팀);
        return 시야;
    }

    internal void 채집원제거(Vector2 위치)
    {
        if (!채집물범위.Remove(위치, out var 범위)) return;
        var 시작 = 바닥.WorldToCell(범위.min);
        var 끝 = 바닥.WorldToCell(범위.max);
        for (int y = 시작.y; y <= 끝.y; y++)
        for (int x = 시작.x; x <= 끝.x; x++)
        {
            var 칸 = new Vector3Int(x, y, 바닥.cellBounds.zMin);
            if (!채집물충돌.TryGetValue(칸, out var 범위들)) continue;
            범위들.Remove(범위);
            if (범위들.Count == 0) 채집물충돌.Remove(칸);
        }
    }

    internal bool 수풀제거(Vector2 위치)
    {
        if (!수풀인가(위치)) return false;
        var 칸 = 바닥.WorldToCell(위치);
        지형칸.Remove(칸);
        지형맵.SetTile(칸, null);
        수풀그림들.RemoveAll(그림 => 그림.칸 == 칸);
        Array.Clear(진영시야들, 0, 진영시야들.Length);
        return true;
    }

    internal bool 수풀인가(Vector2 위치) =>
        지형칸.TryGetValue(바닥.WorldToCell(위치), out var 지형) && 지형 == 종류.수풀;

    internal const float 열린수풀알파 = .42f;

    internal void 수풀투명도갱신(Vector2? 중심, float 초)
    {
        if (!중심.HasValue && !수풀페이드중) return;
        수풀페이드중 = false;
        for (int i = 0; i < 수풀그림들.Count; i++)
        {
            var (칸, 범위, 알파) = 수풀그림들[i];
            var 위치 = 중심.GetValueOrDefault();
            var 가까운점 = new Vector2(Mathf.Clamp(위치.x, 범위.xMin, 범위.xMax),
                Mathf.Clamp(위치.y, 범위.yMin, 범위.yMax));
            bool 열림 = 중심.HasValue && 전장규칙.수풀시야안(위치, 가까운점);
            float 다음알파 = Mathf.MoveTowards(알파, 열림 ? 열린수풀알파 : 1, 초 * 5);
            수풀페이드중 |= 다음알파 < 1;
            if (다음알파 == 알파) continue;
            지형맵.SetColor(칸, new Color(1, 1, 1, 다음알파));
            수풀그림들[i] = (칸, 범위, 다음알파);
        }
    }

    public bool 건설가능(Vector2 위치)
    {
        var 칸 = 바닥.WorldToCell(위치);
        return 칸범위.Contains(칸) && !해변칸.Contains(칸)
            && (!지형칸.TryGetValue(칸, out var 지형) || 지형 == 종류.흙길);
    }

    public int 이동비용(Vector3Int 칸) =>
        지형칸.TryGetValue(칸, out var 지형) ? 지형 switch
        {
            종류.흙길 => 흙길비용,
            종류.습지 or 종류.여울 => 습지비용,
            _ => 평지비용
        } : 평지비용;
    internal string 지형이름(Vector2 위치) =>
        지형칸.TryGetValue(바닥.WorldToCell(위치), out var 지형) ? 지형 switch
        {
            종류.흙길 => "흙길 ↑",
            종류.습지 => "습지 ↓",
            종류.여울 => "여울 ↓",
            _ => 지형.ToString()
        } : "";

    public bool 습지인가(Vector2 위치) =>
        지형칸.TryGetValue(바닥.WorldToCell(위치), out var 지형) && 지형 is 종류.습지 or 종류.여울;

    public bool 바다인가(Vector2 위치) =>
        !칸범위.Contains(바닥.WorldToCell(위치))
        || 지형칸.TryGetValue(바닥.WorldToCell(위치), out var 지형) && 지형 == 종류.바다;

    internal bool 숲인가(Vector2 위치) => 숲인가(바닥.WorldToCell(위치));

    internal static readonly Color32 미니맵바다색 = new(41, 79, 101, 255);
    internal static readonly Color32 미니맵해변색 = new(111, 99, 76, 255);

    internal byte 해안수면농도(Vector2 위치)
    {
        if (절차지도 == null) return 바다인가(위치) ? (byte)255 : (byte)0;
        var 점 = 바닥.LocalToCellInterpolated(바닥.transform.InverseTransformPoint(위치)) - 바닥.tileAnchor;
        int x = Mathf.FloorToInt(점.x), y = Mathf.FloorToInt(점.y);
        int 모양 = 절차지도.해안모서리(x - 칸범위.xMin, y - 칸범위.yMin);
        if (모양 is 0 or 15) return 모양 == 15 ? (byte)255 : (byte)0;

        float 아래 = Mathf.Lerp((모양 & 8) != 0 ? 1 : 0, (모양 & 4) != 0 ? 1 : 0, 점.x - x);
        float 위 = Mathf.Lerp((모양 & 1) != 0 ? 1 : 0, (모양 & 2) != 0 ? 1 : 0, 점.x - x);
        return (byte)Mathf.RoundToInt(255 * Mathf.InverseLerp(.35f, .65f, Mathf.Lerp(아래, 위, 점.y - y)));
    }

    public Color32 지도색(Vector2 위치)
    {
        var 칸 = 바닥.WorldToCell(위치);
        if (!칸범위.Contains(칸)) return 미니맵바다색;
        if (숲은신칸.Contains(칸)) return new Color32(44, 97, 58, 255);
        if (지형칸.TryGetValue(칸, out var 지형))
            return 지형 switch
            {
                종류.수풀 => new Color32(77, 117, 76, 255),
                종류.숲 => new Color32(44, 97, 58, 255),
                종류.습지 => new Color32(89, 115, 103, 255),
                종류.바위 => new Color32(126, 130, 111, 255),
                종류.흙길 => new Color32(130, 108, 77, 255),
                종류.바다 => 미니맵바다색,
                종류.강 => new Color32(52, 100, 125, 255),
                종류.여울 => new Color32(91, 132, 137, 255),
                _ => new Color32(58, 108, 133, 255)
            };
        return 해변칸.Contains(칸) ? 미니맵해변색 : new Color32(52, 78, 68, 255);
    }

    Sprite 그림(Texture2D 그림판, int x, int y, int 너비, int 높이, Vector2 중심, float 픽셀밀도 = 24)
    {
        var 그림 = Sprite.Create(그림판, new Rect(x, 그림판.height - y - 높이, 너비, 높이), 중심,
            픽셀밀도, 0, SpriteMeshType.FullRect);
        그래픽.Add(그림);
        return 그림;
    }

    Tile 타일(Sprite 그림)
    {
        var 타일 = ScriptableObject.CreateInstance<Tile>();
        타일.sprite = 그림;
        타일.colliderType = Tile.ColliderType.None;
        그래픽.Add(타일);
        return 타일;
    }

    public void Dispose()
    {
        if (지형맵 != null) 지형맵.ClearAllTiles();
        if (해안맵 != null) 해안맵.ClearAllTiles();
        if (바닥 != null)
            foreach (var (칸, 원본) in 잔디경계원본) 바닥.SetTile(칸, 원본);
        foreach (var 오브젝트 in 그래픽)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(오브젝트);
            else UnityEngine.Object.DestroyImmediate(오브젝트);
        }
    }
}
