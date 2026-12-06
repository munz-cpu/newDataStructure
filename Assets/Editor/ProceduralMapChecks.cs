using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class ProceduralMapChecks
{
    static readonly Assembly Runtime = typeof(신들의전쟁).Assembly;
    static readonly Type LayoutType = Runtime.GetType("전장지도");
    static readonly Type TransferType = Runtime.GetType("전장지도전송");
    static readonly Type ManifestType = Runtime.GetType("전장지도안내");
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    [MenuItem("DivineWar/Validation/Procedural Map")]
    public static void Run()
    {
        var settings = 전장지도설정.제한(96, int.MaxValue, -1730044, 6);
        Require(settings.원천수 < 전장규칙.최대자원원천개수 && settings.시련수 < 6, "Small-map limits");
        var tuning = 전장지도배치설정.기본;
        tuning.회관간격 = 32;
        var first = Generate(settings, tuning, 4, 91);
        var repeat = Generate(settings, tuning, 4, 91);
        var newStarts = Generate(settings, tuning, 4, 192);
        byte[] bytes = (byte[])Transfer("직렬화", first);
        Require(bytes.SequenceEqual((byte[])Transfer("직렬화", repeat)), "Deterministic replay");
        Require(!Field<int[]>(first, "회관들").SequenceEqual(Field<int[]>(newStarts, "회관들")), "Independent hall seed");
        Require(Field<byte[]>(first, "지형").SequenceEqual(Field<byte[]>(newStarts, "지형"))
            && SameResources(first, newStarts)
            && Field<int[]>(first, "시련들").SequenceEqual(Field<int[]>(newStarts, "시련들")), "Hall seed changes only halls");

        var withoutTrials = 전장지도설정.제한(96, settings.원천수, settings.시드, 0);
        var peaceful = Generate(withoutTrials, tuning, 4, 91);
        Require(Field<int[]>(peaceful, "시련들").Length == 0 &&
            SameResources(first, peaceful),
            "Disabling trials leaves the resources in place");

        var manifest = Activator.CreateInstance(ManifestType);
        ManifestType.GetField("설정").SetValue(manifest, settings);
        ManifestType.GetField("회관들").SetValue(manifest, Field<int[]>(first, "회관들"));
        ManifestType.GetField("해시").SetValue(manifest, Transfer("해시", bytes));
        string compressed = (string)Transfer("압축", bytes);
        var restored = Transfer("복원", compressed, manifest);
        Require(bytes.SequenceEqual((byte[])Transfer("직렬화", restored)), "Authoritative map recovery");
        bytes[16] ^= 1;
        try
        {
            Transfer("복원", Transfer("압축", bytes), manifest);
            throw new InvalidOperationException("Corrupted terrain passed digest verification.");
        }
        catch (TargetInvocationException ex) when (ex.InnerException is InvalidDataException) { }

        CheckScene(first, settings, tuning);
        Debug.Log("[DivineWar] PROCEDURAL_MAP_VALIDATED");
    }

    [MenuItem("DivineWar/Validation/Procedural Map Seed Sweep")]
    static void RunSeedSweepMenu() => RunSeedSweep();

    public static int RunSeedSweep()
    {
        int verified = 0;
        foreach (int width in new[] { 96, 97, 136, 173, 220 })
        for (int seed = -50; seed < 50; seed++)
        for (int gap = 2; gap <= 4; gap++)
        {
            var settings = 전장지도설정.제한(width, int.MaxValue, seed, int.MaxValue);
            var tuning = 전장지도배치설정.기본;
            tuning.자원간격 = gap;
            tuning.자원과시련간격 = 6;
            tuning.시련간격 = 12;
            tuning.회관간격 = 32;
            try
            {
                var layout = Generate(settings, tuning, 2 + Math.Abs(seed) % 3, 151 * seed + 9);
                CheckLayout(layout, settings);
                verified++;
            }
            catch (Exception error)
            {
                throw new InvalidOperationException($"Map width {width}, seed {seed}, spacing {gap}", error);
            }
        }
        Debug.Log($"[DivineWar] PROCEDURAL_MAP_SEEDS_VALIDATED {verified}");
        return verified;
    }

    static void CheckLayout(object layout, 전장지도설정 settings)
    {
        byte[] terrain = Field<byte[]>(layout, "지형");
        var groups = Field<Array>(layout, "원천들");
        var trials = Field<int[]>(layout, "시련들");
        var halls = Field<int[]>(layout, "회관들");
        byte[] bytes = (byte[])Transfer("직렬화", layout);
        var manifest = Activator.CreateInstance(ManifestType);
        ManifestType.GetField("설정").SetValue(manifest, settings);
        ManifestType.GetField("회관들").SetValue(manifest, halls);
        ManifestType.GetField("해시").SetValue(manifest, Transfer("해시", bytes));
        Require(bytes.SequenceEqual((byte[])Transfer("직렬화", Transfer("복원", Transfer("압축", bytes), manifest))),
            "Compressed map round trip");
        Require(groups.Length == settings.원천수 && trials.Length == settings.시련수, "Exact resource and trial counts");

        var sources = Runtime.GetType("지도자원배치");
        var memberCount = sources.GetMethod("구성수");
        var occupied = new HashSet<int>();
        var kinds = new HashSet<object>();
        foreach (object group in groups)
        {
            object kind = group.GetType().GetField("종류").GetValue(group);
            kinds.Add(kind);
            int count = (int)memberCount.Invoke(null, new[] { kind });
            for (int i = 0; i < count; i++)
            {
                int cell = (int)group.GetType().GetMethod("구성칸").Invoke(group, new object[] { i });
                Require(occupied.Add(cell), "Unique resource footprint");
            }
        }
        Require(kinds.Count == 12, "All 12 source kinds");
        int width = settings.너비;
        var terrainKind = Runtime.GetType("지형칸종류");
        byte sea = Convert.ToByte(Enum.Parse(terrainKind, "바다"));
        byte pond = Convert.ToByte(Enum.Parse(terrainKind, "연못"));
        byte rock = Convert.ToByte(Enum.Parse(terrainKind, "바위"));
        byte river = Convert.ToByte(Enum.Parse(terrainKind, "강"));
        byte ford = Convert.ToByte(Enum.Parse(terrainKind, "여울"));
        byte brush = Convert.ToByte(Enum.Parse(terrainKind, "수풀"));
        var fordRows = Enumerable.Range(0, terrain.Length).Where(i => terrain[i] == ford).Select(i => i / width).ToHashSet();
        Require(terrain.Count(tile => tile == river) > settings.너비 && fordRows.Count(y => !fordRows.Contains(y - 1)) == 3,
            "The central river includes broad ford crossings");
        Require(terrain.Count(tile => tile == brush) >= terrain.Count(tile => tile != sea) / 10, "Dense brush cover");
        Require(!terrain.Contains(pond) && !terrain.Contains(rock), "Procedural generation omits ponds and rock patches");
        for (int i = 0; i < terrain.Length; i++)
            if (i < width || i >= terrain.Length - width || i % width == 0 || i % width == width - 1)
                Require(terrain[i] == sea, "Outer border is sea");
        var reached = new HashSet<int> { halls[0] };
        var pending = new Queue<int>();
        pending.Enqueue(halls[0]);
        while (pending.TryDequeue(out int current))
            foreach (int next in Neighbors(current))
            {
                if (terrain[next] == sea || terrain[next] == pond || terrain[next] == rock || terrain[next] == river
                    || occupied.Contains(next) || !reached.Add(next)) continue;
                pending.Enqueue(next);
            }
        Require(halls.Concat(trials).All(reached.Contains), "Halls and trials stay connected");
        Require(Enumerable.Range(0, terrain.Length).Where(cell => terrain[cell] == ford).All(reached.Contains),
            "All ford approaches remain accessible");
        Require(occupied.All(cell => Neighbors(cell).Any(reached.Contains)), "Each resource can be approached");

        IEnumerable<int> Neighbors(int cell)
        {
            if (cell >= width) yield return cell - width;
            if (cell < terrain.Length - width) yield return cell + width;
            if (cell % width != 0) yield return cell - 1;
            if (cell % width != width - 1) yield return cell + 1;
        }
    }

    static bool SameResources(object first, object second) =>
        ResourceLayout(first).SequenceEqual(ResourceLayout(second));

    static IEnumerable<int> ResourceLayout(object layout)
    {
        var count = Runtime.GetType("지도자원배치").GetMethod("구성수");
        foreach (object group in Field<Array>(layout, "원천들"))
        {
            var type = group.GetType();
            object kind = type.GetField("종류").GetValue(group);
            yield return Convert.ToInt32(kind);
            var member = type.GetMethod("구성칸");
            int size = (int)count.Invoke(null, new[] { kind });
            for (int i = 0; i < size; i++) yield return (int)member.Invoke(group, new object[] { i });
        }
    }

    static object Generate(전장지도설정 settings, 전장지도배치설정 tuning, int players, int hallSeed)
    {
        var layout = LayoutType.GetMethod("생성").Invoke(null, new object[] { settings, tuning });
        var regionType = Runtime.GetType("회관시작구역");
        var regions = Activator.CreateInstance(regionType, layout);
        LayoutType.GetField("회관들").SetValue(layout,
            regionType.GetMethod("회관배치").Invoke(regions, new object[] { players, hallSeed, tuning.회관간격 }));
        return layout;
    }

    static void CheckScene(object layout, 전장지도설정 settings, 전장지도배치설정 tuning)
    {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Main.unity");
        try
        {
            var game = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<신들의전쟁>(true)).Single();
            T SceneField<T>(string name) => (T)typeof(신들의전쟁).GetField(name, Hidden).GetValue(game);
            var ground = SceneField<Tilemap>("바닥타일맵");
            var shore = SceneField<Tilemap>("해안타일맵");
            var terrainType = Runtime.GetType("전장지형");
            using var terrain = (IDisposable)Activator.CreateInstance(terrainType, Hidden, null,
                new object[] { ground, SceneField<Tilemap>("지형타일맵"), shore, SceneField<TileBase[]>("해변타일"),
                    SceneField<TileBase[]>("흙타일"), SceneField<자원지점[]>("자원들"),
                    SceneField<SpriteRenderer>("숲나무프리팹"), layout, true }, null);
            var nodes = (자원지점[])terrainType.GetProperty("자원들", Hidden).GetValue(terrain);
            var navigation = (격자길찾기)Activator.CreateInstance(typeof(격자길찾기), Hidden,
                null, new object[] { ground, null, terrain }, null);
            var water = (Func<Vector2, bool>)terrainType.GetMethod("바다인가").CreateDelegate(typeof(Func<Vector2, bool>), terrain);
            var buildable = (Func<Vector2, bool>)terrainType.GetMethod("건설가능").CreateDelegate(typeof(Func<Vector2, bool>), terrain);
            var sea = new Vector2(navigation.전장범위.xMin + .5f, navigation.전장범위.yMin + .5f);
            Require(navigation.전장범위.width == settings.너비 && water(sea) && !navigation.정적통행가능(sea)
                && !buildable(sea) && shore.HasTile(ground.WorldToCell(sea)), "Water renders and blocks movement and construction");
            var atlas = Resources.Load<Texture2D>("island-shore");
            var coastTiles = new List<Vector3Int>();
            foreach (var cell in shore.cellBounds.allPositionsWithin)
                if (shore.GetSprite(cell)?.texture == atlas) coastTiles.Add(cell);
            var cellSize = shore.layoutGrid.cellSize;
            Require(atlas != null && coastTiles.Select(cell => shore.GetSprite(cell).rect).Distinct().Count() >= 8
                && coastTiles.All(cell => shore.GetTransformMatrix(cell).GetColumn(3) == new Vector4(cellSize.x * .5f, cellSize.y * .5f, 0, 1)),
                "The shoreline atlas uses several masks centered between terrain cells");
            Require(nodes.Length > settings.원천수 && nodes.Select(node => node.재화번호).Distinct().Count() == 5
                && nodes.All(node => node.오브젝트 != null && node.오브젝트.GetComponent<SpriteRenderer>().sprite != null),
                "Clusters expand into individual visible harvest nodes");
            Require(nodes.Where(node => node.재화번호 == 4)
                .All(node => node.오브젝트.GetComponent<SpriteRenderer>().sprite.name == "mineral"),
                "Mineral nodes use the mineral ore sprite");
            var overlay = SceneField<Tilemap>("지형타일맵");
            var terrainAtlas = Resources.Load<Texture2D>("battle-terrain");
            var dirtEdges = Resources.Load<Texture2D>("grass-dirt-edges");
            foreach (var cell in overlay.cellBounds.allPositionsWithin)
            {
                var sprite = overlay.GetSprite(cell);
                Require(sprite == null || sprite.texture != terrainAtlas || sprite.rect.width != 112, "No repeated peak tiles");
            }
            foreach (var cell in ground.cellBounds.allPositionsWithin)
                Require(ground.GetSprite(cell)?.texture != dirtEdges, "No standalone dirt edge overlays");
            Require(!ground.transform.Find("흙길 가장자리").gameObject.activeSelf
                && !ground.layoutGrid.transform.parent.Find("물").gameObject.activeSelf,
                "Authored road fragments and pond sprites are hidden on generated maps");
            int overlayOrder = overlay.GetComponent<TilemapRenderer>().sortingOrder;
            var depth = terrainType.GetMethod("깊이순서", BindingFlags.Static | BindingFlags.NonPublic);
            float largestNorth = 전장규칙.최대지도너비 * .5f;
            Require((int)depth.Invoke(null, new object[] { largestNorth }) - 2 > overlayOrder
                && nodes.All(node => node.오브젝트.GetComponent<SpriteRenderer>().sortingOrder > overlayOrder),
                "Even northern resources are above the brush layer");
            Require(nodes.All(node => !water(node.위치) && !navigation.정적통행가능(node.위치)),
                "Resource footprints on accessible land");
            CheckForestConcealment(terrainType, terrain, ground, navigation);

            var tile = LayoutType.GetMethod("타일칸");
            Vector2 World(int cell) => ground.GetCellCenterWorld((Vector3Int)tile.Invoke(layout, new object[] { cell, ground.cellBounds.zMin }));
            var terrainKinds = Runtime.GetType("지형칸종류");
            var cells = Field<byte[]>(layout, "지형");
            Vector2 RiverCell(string kind) => World(Array.IndexOf(cells, Convert.ToByte(Enum.Parse(terrainKinds, kind))));
            var river = RiverCell("강");
            var ford = RiverCell("여울");
            bool WaterSurface(Vector2 point)
            {
                var cell = ground.WorldToCell(point);
                var sprite = shore.GetSprite(cell);
                return sprite != null && (sprite.texture == atlas
                    || sprite.texture == terrainAtlas && sprite.rect == new Rect(0, terrainAtlas.height - 144, 24, 24))
                    && shore.GetTransformMatrix(cell).GetColumn(3) == new Vector4(cellSize.x * .5f, cellSize.y * .5f, 0, 1);
            }
            Require(WaterSurface(river) && !navigation.정적통행가능(river) && !buildable(river),
                "Deep river is rendered and blocks movement and construction");
            Require(WaterSurface(ford) && navigation.정적통행가능(ford) && !buildable(ford),
                "A rendered ford allows crossing and keeps construction off the channel");
            var halls = Array.ConvertAll(Field<int[]>(layout, "회관들"), World);
            for (int i = 0; i < halls.Length; i++)
            {
                Require(buildable(halls[i]) && buildable(halls[i] + Vector2.up * 3), "A hall has open construction space");
                foreach (int stock in new[] { 0, 1 })
                    Require(nodes.Any(node => node.재화번호 == stock && Vector2.Distance(node.위치, halls[i]) < 9),
                        "Each faction can reach starter wood and stone");
                for (int j = 0; j < i; j++)
                    Require(Vector2.Distance(halls[i], halls[j]) >= tuning.회관간격, "Hall spacing");
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static void CheckForestConcealment(Type terrainType, object terrain, Tilemap ground, 격자길찾기 navigation)
    {
        var forest = (HashSet<Vector3Int>)terrainType.GetField("숲은신칸", Hidden).GetValue(terrain);
        var naturalBrush = (Func<Vector2, bool>)terrainType.GetMethod("수풀인가", Hidden)
            .CreateDelegate(typeof(Func<Vector2, bool>), terrain);
        var concealedTerrain = (Func<Vector2, bool>)terrainType.GetMethod("은신지형인가")
            .CreateDelegate(typeof(Func<Vector2, bool>), terrain);
        var inside = forest.Select(cell => (Vector2)ground.GetCellCenterWorld(cell))
            .First(point => navigation.정적통행가능(point) && !naturalBrush(point));
        Vector2? uncovered = null;
        foreach (var cell in ground.cellBounds.allPositionsWithin)
        {
            Vector2 point = ground.GetCellCenterWorld(cell);
            if ((point - inside).sqrMagnitude is not (> 9 and < 48)
                || !navigation.정적통행가능(point) || concealedTerrain(point)) continue;
            uncovered = point;
            break;
        }
        Vector2 outside = uncovered ?? throw new InvalidOperationException("No open ground near the forest");
        var state = new 전장상태 { 대상들 = new 전장대상[전장규칙.전체칸] };
        var observer = new 전장대상 { 팀 = 0, 종류 = 대상종류.왕, 위치 = outside, 체력 = 100 };
        var target = new 전장대상 { 팀 = 1, 종류 = 대상종류.왕, 위치 = inside, 체력 = 100 };
        state.대상들[전장규칙.왕번호(0)] = observer;
        state.대상들[전장규칙.왕번호(1)] = target;
        var hidden = typeof(전장규칙).GetMethod("은신중", BindingFlags.Static | BindingFlags.NonPublic);
        var visible = typeof(전장규칙).GetMethod("전투대상보임", BindingFlags.Static | BindingFlags.NonPublic);
        bool HiddenNow() => (bool)hidden.Invoke(null, new[] { state, terrain, target });
        bool VisibleTo(int team) => (bool)visible.Invoke(null, new[] { state, terrain, (object)team, target });

        Require(HiddenNow() && !VisibleTo(0) && VisibleTo(1), "Units can hide on walkable forest floor");
        observer.위치 = inside + Vector2.right;
        Require(VisibleTo(0), "Nearby enemies can spot units hiding in the forest");
        target.위치 = outside;
        Require(!HiddenNow(), "Leaving cover ends forest concealment");
    }

    static T Field<T>(object layout, string name) => (T)LayoutType.GetField(name).GetValue(layout);
    static object Transfer(string method, params object[] args) => TransferType.GetMethod(method).Invoke(null, args);
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
