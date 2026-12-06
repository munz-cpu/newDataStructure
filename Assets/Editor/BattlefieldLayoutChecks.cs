using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class BattlefieldLayoutChecks
{
    [MenuItem("DivineWar/Validation/Battlefield Layout")]
    public static void Run() => Run(false);

    [MenuItem("DivineWar/Validation/Brush Visibility")]
    public static void RunBrushVisibility() => Run(true);

    [MenuItem("DivineWar/Validation/Brush Occlusion")]
    public static void RunBrushOcclusion()
    {
        var sightType = typeof(전장규칙).Assembly.GetType("전장시야");
        const BindingFlags methods = BindingFlags.Instance | BindingFlags.NonPublic;
        Func<Vector2, bool> cover = point => point.x >= 5 && point.x < 6 && point.y >= 5 && point.y < 8;
        var sight = Activator.CreateInstance(sightType, methods, null, new object[] { new Rect(0, 0, 14, 14), cover }, null);
        var update = sightType.GetMethod("갱신", methods);
        var hidden = sightType.GetMethod("가려짐", methods, null, new[] { typeof(Vector2) }, null);
        var shadow = sightType.GetMethod("그늘", methods);
        var observer = new 전장대상 { 팀 = 0, 위치 = new Vector2(3.25f, 6.25f), 체력 = 100 };
        var farObserver = new 전장대상 { 팀 = 1, 위치 = new Vector2(8.25f, 6.25f), 체력 = 100 };
        var state = new 전장상태 { 대상들 = new[] { observer, farObserver } };
        var farSide = new Vector2(7.25f, 6.25f);
        var extendedShadow = new Vector2(10.25f, 6.25f);
        void UpdateSight()
        {
            state.시간 += .11f;
            update.Invoke(sight, new object[] { state, 0 });
        }
        bool Hidden(Vector2 point) => (bool)hidden.Invoke(sight, new object[] { point });
        byte Shade(Vector2 point) => (byte)shadow.Invoke(sight, new object[] { Mathf.FloorToInt(point.y * 2) * 28 + Mathf.FloorToInt(point.x * 2) });

        UpdateSight();
        var openGround = new Vector2(4.25f, 6.25f);
        int centerShade = Shade(farSide);
        int edgeShade = Shade(new Vector2(7.25f, 9.25f));
        Require(Hidden(farSide) && centerShade > 200 && !Hidden(openGround) && Shade(openGround) == 0,
            "Brush blocks the far side while leaving the near side lit");
        Require(edgeShade > 0 && edgeShade < centerShade, "The edge of the shadow has an intermediate shade");
        Require(Hidden(extendedShadow) && Shade(extendedShadow) > 100 && Shade(new Vector2(11.75f, 6.25f)) == 0,
            "The shadow extends past six units and ends outside eight units");
        farObserver.팀 = 0;
        UpdateSight();
        Require(!Hidden(farSide) && Shade(farSide) == 0 && !Hidden(extendedShadow) && Shade(extendedShadow) == 0,
            "An ally beyond the brush clears both near and extended shadows");
        farObserver.체력 = 0;
        UpdateSight();
        Require(Hidden(farSide), "A dead ally does not supply vision");
        state.지대들.Add(new 스킬지대 { 종류 = 지대종류.시야, 팀 = 0, 위치 = farSide, 반경 = 1 });
        UpdateSight();
        Require(!Hidden(farSide) && Shade(farSide) == 0, "Scouting overrides a brush shadow");
        state.지대들.Clear();
        observer.위치 = new Vector2(3.25f, 11.25f);
        var skillFarSide = new Vector2(7.25f, 11.25f);
        UpdateSight();
        Require(!Hidden(skillFarSide), "Ground is visible before a skill grows brush");
        state.지대들.Add(new 스킬지대 { 종류 = 지대종류.수풀, 팀 = 1, 위치 = new Vector2(5.75f, 11.25f), 반경 = 1 });
        UpdateSight();
        Require(Hidden(skillFarSide), "Skill brush casts a shadow");
        state.지대들.Clear();
        UpdateSight();
        Require(!Hidden(skillFarSide) && Shade(skillFarSide) == 0, "Expired skill brush releases its shadow");

        var fog = Resources.Load<Shader>("전장 안개");
        Require(fog != null && !ShaderUtil.ShaderHasError(fog), "Fog and shadow shader compiles");
        CheckFogShadowRendering(fog);
        Debug.Log($"Brush occlusion checks passed. Soft edge {edgeShade}, center {centerShade}, allied reveal 0.");
    }

    static void CheckFogShadowRendering(Shader fog)
    {
        var mask = new Texture2D(4, 1, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
        var material = new Material(fog);
        var result = new Texture2D(256, 8, TextureFormat.RGBA32, false, true);
        var target = RenderTexture.GetTemporary(result.width, result.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var previous = RenderTexture.active;
        try
        {
            mask.SetPixels32(new Color32[] { new(255, 255, 0, 255), new(255, 255, 0, 0), new(255, 0, 0, 0), new(0, 0, 0, 0) });
            mask.Apply();
            material.SetTexture("_Exploration", mask);
            Color32[] Render(float progress, Color background)
            {
                RenderTexture.active = target;
                GL.Clear(false, true, background);
                material.SetFloat("_ShadowProgress", progress);
                Graphics.Blit(Texture2D.whiteTexture, target, material);
                result.ReadPixels(new Rect(0, 0, result.width, result.height), 0, 0);
                var pixels = result.GetPixels32();
                return new[] { pixels[32], pixels[96], pixels[159], pixels[224] };
            }

            var before = Render(0, Color.clear);
            var changing = Render(.5f, Color.clear);
            var after = Render(1, Color.clear);
            Require(before[0].a == 255 && after[0].a == 255 && before[1].a is >= 89 and <= 94 && before[3].a == 0,
                "Full fog stays opaque, open shadow is subtle, and clear ground stays transparent");
            Require(before[1].r == 0 && before[1].g == 0 && before[1].b == 0 && before[0].b > 0,
                "Explored shadow is neutral black and unexplored fog carries its own color");
            Require(before[2].a > changing[2].a && changing[2].a > after[2].a && after[2].a <= 2,
                "Revealed ground fades smoothly to clear");
            var terrain = Render(1, new Color(.36f, .65f, .27f, 1));
            bool TerrainColorRetained(byte shaded, byte lit) => lit > 0 && Mathf.Abs(shaded / (float)lit - .64f) < .025f;
            Require(TerrainColorRetained(terrain[1].r, terrain[3].r) && TerrainColorRetained(terrain[1].g, terrain[3].g)
                && TerrainColorRetained(terrain[1].b, terrain[3].b), "Black shadow preserves ground color and detail");
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(result);
            UnityEngine.Object.DestroyImmediate(material);
            UnityEngine.Object.DestroyImmediate(mask);
        }
    }

    [MenuItem("DivineWar/Validation/Resource Footprints")]
    public static void RunResourceFootprints() => Run(false, resourceOnly: true);

    [MenuItem("DivineWar/Validation/Seeded Brush Coverage")]
    public static void RunSeededBrushCoverage()
    {
        foreach (int seed in new[] { 1, 374, 831, 42815 }) Run(false, seed: seed);
    }

    [MenuItem("DivineWar/Validation/Generated Map Scale")]
    public static void RunGeneratedMapScale()
    {
        int minimum = 전장규칙.최소지도너비, maximum = 전장규칙.최대지도너비;
        var small = Generate(374, minimum);
        var large = Generate(374, maximum);
        Require(large.Land.Count > small.Land.Count * 3f && large.Walkable > small.Walkable * 3,
            $"Room scale changes both land and playable area ({small.Walkable} -> {large.Walkable} walkable tiles).");
        Require(large.Bounds.width == maximum && small.Bounds.width == minimum && large.Bounds.height > small.Bounds.height,
            "Navigation and camera bounds match the selected width in tiles.");
        const int customWidth = 173;
        Require(Generate(374, customWidth).Bounds.width == customWidth, "An odd custom map width is applied exactly.");
        Require(large.Land.SetEquals(Generate(374, maximum).Land), "Same seed and map width generate the same land.");
        Require(!large.Land.SetEquals(Generate(831, maximum).Land), "Changing seed generates a different coastline.");
        var sparse = Generate(374, minimum, 전장규칙.최소자원원천개수);
        var dense = Generate(374, minimum, 전장규칙.최대자원원천개수);
        Require(sparse.Nodes.Length == 전장규칙.최소자원원천개수 && dense.Nodes.Length == 전장규칙.최대자원원천개수,
            "The selected absolute node count must be available even on the smallest map.");
        Require(sparse.Land.SetEquals(dense.Land), "Resource quantity must preserve the seeded coastline.");
        Require(dense.Nodes.SequenceEqual(Generate(374, minimum, 전장규칙.최대자원원천개수).Nodes),
            "Peers must generate the same resource nodes in the same order.");
        RunMinimapLayout();
        Debug.Log($"Generated map dimensions passed. Land tiles: {small.Land.Count} at width {minimum}, {large.Land.Count} at width {maximum}.");

        static (HashSet<Vector3Int> Land, Rect Bounds, Vector3[] Nodes, int Walkable) Generate(int seed, int size, int nodeCount = 0)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Main.unity");
            try
            {
                var game = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<신들의전쟁>(true)).Single();
                T Field<T>(string name) => (T)typeof(신들의전쟁).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game);
                var ground = Field<Tilemap>("바닥타일맵");
                var obstacles = Field<Tilemap>("장애물타일맵");
                var starts = Field<Transform[]>("시작지점들");
                var terrainType = typeof(격자길찾기).Assembly.GetType("전장지형");
                var resources = Field<자원지점[]>("자원들");
                using var terrain = (IDisposable)Activator.CreateInstance(terrainType, ground, obstacles, Field<Tilemap>("지형타일맵"),
                    Field<TileBase[]>("해변타일"), Field<TileBase[]>("흙타일"), resources, Field<Array>("전술지형"),
                    false, Field<SpriteRenderer>("숲나무프리팹"), seed, Field<Tilemap>("해안타일맵"), size, starts, nodeCount);
                var nodes = (자원지점[])terrainType.GetProperty("자원들", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(terrain);
                var seaAt = (Func<Vector2, bool>)terrainType.GetMethod("바다인가").CreateDelegate(typeof(Func<Vector2, bool>), terrain);
                var land = new HashSet<Vector3Int>();
                foreach (var cell in ground.cellBounds.allPositionsWithin)
                    if (ground.HasTile(cell) && !seaAt(ground.GetCellCenterWorld(cell))) land.Add(cell);
                var nav = (격자길찾기)Activator.CreateInstance(typeof(격자길찾기), BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new object[] { ground, obstacles, terrain }, null);
                int walkable = land.Count(cell => nav.정적통행가능(ground.GetCellCenterWorld(cell)));
                var jobs = Enumerable.Repeat((왕직업.지휘관, 왕직업목록.기본장착), 전장규칙.최대진영수).ToArray();
                var rules = new 전장규칙(nodes, nav, Array.ConvertAll(starts, start => (Vector2)start.position),
                    jobs, seed, 자원원천개수: nodeCount, 지도크기: size);
                var halls = Enumerable.Range(0, jobs.Length)
                    .Select(team => rules.상태.대상들[전장규칙.회관번호(team)].위치).ToArray();
                var path = new List<Vector2>();
                var firstKing = rules.상태.대상들[전장규칙.왕번호(0)].위치;
                var bounds = nav.전장범위;
                for (int team = 0; team < halls.Length; team++)
                {
                    var king = rules.상태.대상들[전장규칙.왕번호(team)];
                    Require(nav.정적통행가능(king.위치), $"Faction {team + 1} starts on walkable terrain at width {size}.");
                    Require(halls[team].x >= bounds.xMin + 4 && halls[team].x < bounds.xMax - 4
                        && halls[team].y >= bounds.yMin + 4 && halls[team].y < bounds.yMax - 4,
                        $"Faction {team + 1} starts away from the edge at width {size}.");
                    var approach = nav.중심정렬(halls[team] + Vector2.down * 1.1f);
                    nav.구하기(firstKing, approach, path);
                    Require(path.Count > 0 && path[^1] == approach,
                        $"Faction {team + 1} hall entrance is reachable from the battlefield at width {size}.");
                    for (int opponent = 0; opponent < team; opponent++)
                        Require((halls[team] - halls[opponent]).sqrMagnitude >= 196f, "Four-faction starts are too close.");
                }
                return (land, nav.전장범위, Array.ConvertAll(nodes, node => node.위치), walkable);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }

    [MenuItem("DivineWar/Validation/Minimap Layout")]
    public static void RunMinimapLayout()
    {
        var fit = (Func<Rect, Vector2, Rect>)typeof(신들의전쟁)
            .GetMethod("미니맵그림범위", BindingFlags.Static | BindingFlags.NonPublic)
            .CreateDelegate(typeof(Func<Rect, Vector2, Rect>));
        foreach (var frame in new[] { new Rect(40, 60, 300, 180), new Rect(40, 60, 120, 180) })
        foreach (var world in new[] { new Vector2(96, 62), new Vector2(173, 112), new Vector2(220, 142) })
        {
            var map = fit(frame, world);
            Require((map.center - frame.center).sqrMagnitude < .001f, "The terrain is centered in the sea frame.");
            Require(map.width <= frame.width + .001f && map.height <= frame.height + .001f
                && (Mathf.Approximately(map.width, frame.width) || Mathf.Approximately(map.height, frame.height)),
                "Every map size fills the available frame along its limiting axis.");
            Require(Mathf.Approximately(map.width / world.x, map.height / world.y), "The terrain aspect ratio is preserved.");
        }
    }

    static void CheckResourceCollision(격자길찾기 map, 자원지점[] resources, object terrain, Type terrainType)
    {
        var path = new List<Vector2>();
        var blocked = terrainType.GetMethod("채집물에막힘", BindingFlags.Instance | BindingFlags.NonPublic);
        var crosses = terrainType.GetMethod("채집물이동차단", BindingFlags.Instance | BindingFlags.NonPublic);
        bool Footprint(Vector2 point) => (bool)blocked.Invoke(terrain, new object[] { point });
        bool Crosses(Vector2 start, Vector2 end) => (bool)crosses.Invoke(terrain, new object[] { start, end });
        foreach (var resource in resources.Where(resource => resource.재화번호 is >= 1 and <= 4))
        {
            var obj = resource.오브젝트;
            Vector2 At(float x, float y) => obj.TransformPoint(new Vector3(x, y));
            var center = At(0, 0);
            Require(!map.정적통행가능(center) && Footprint(At(-.72f, 0)) && Footprint(At(.69f, 0))
                && Footprint(At(0, -.33f)) && !Footprint(At(0, .47f)), $"Shallow resource footprint: {obj.name}");
            Require(Crosses(At(-1.2f, 0), At(1.2f, 0)) && !Crosses(At(-.65f, .47f), At(.65f, .47f)),
                $"Crossing blocks only at the base: {obj.name}");
            bool gatherable = false;
            foreach (var offset in new[] { Vector2.right, Vector2.up, Vector2.left, Vector2.down })
            {
                var start = At(offset.x * 1.3f, offset.y * 1.3f);
                if (!map.정적통행가능(start)) continue;
                Require(!Footprint(map.방향이동(start, center)), $"Direct movement stops at {obj.name}");
                map.구하기(start, center, path);
                var approach = path.Count > 0 ? path[^1] : start;
                gatherable |= map.채집거리안(approach, center);
                Require(path.All(map.정적통행가능), $"Path stays outside {obj.name}");
            }
            Require(gatherable, $"Resource remains in gathering range: {obj.name}");
        }
    }

    static void Run(bool brushOnly, bool resourceOnly = false, int seed = 0)
    {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Main.unity");
        try
        {
            var game = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<신들의전쟁>(true)).Single();
            T Field<T>(string name) => (T)typeof(신들의전쟁).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(game);
            var ground = Field<Tilemap>("바닥타일맵");
            var originalGroundBounds = ground.cellBounds;
            var obstacles = Field<Tilemap>("장애물타일맵");
            var overlay = Field<Tilemap>("지형타일맵");
            var shore = Field<Tilemap>("해안타일맵");
            Require(shore != null && ground.GetComponent<TilemapRenderer>().sortingOrder < shore.GetComponent<TilemapRenderer>().sortingOrder
                && shore.GetComponent<TilemapRenderer>().sortingOrder < overlay.GetComponent<TilemapRenderer>().sortingOrder,
                "The authored shore lies above the ground and below brush");
            var resources = Field<자원지점[]>("자원들");
            var starts = Array.ConvertAll(Field<Transform[]>("시작지점들"), point => (Vector2)point.position);
            var markers = Array.ConvertAll(Field<시련표식[]>("시련들"), marker => (Vector2)marker.transform.position);
            var tree = Field<SpriteRenderer>("숲나무프리팹");
            var assembly = typeof(격자길찾기).Assembly;
            var terrainType = assembly.GetType("전장지형");
            using var terrain = (IDisposable)Activator.CreateInstance(terrainType, ground, obstacles, overlay, Field<TileBase[]>("해변타일"),
                Field<TileBase[]>("흙타일"), resources, Field<Array>("전술지형"), seed == 0, tree, seed, shore);
            var constructor = typeof(격자길찾기).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(Tilemap), typeof(Tilemap), terrainType }, null);
            var canBuild = typeof(격자길찾기).GetMethod("건설지형가능", BindingFlags.Instance | BindingFlags.NonPublic);
            var concealed = terrainType.GetMethod("은신지형인가");
            var leapCrossesForest = terrainType.GetMethod("도약이숲을가로지름");
            var arguments = new object[] { ground, obstacles, terrain };
            var map = (격자길찾기)constructor.Invoke(arguments);
            if (seed != 0)
            {
                var brushMethod = terrainType.GetMethod("수풀인가", BindingFlags.Instance | BindingFlags.NonPublic);
                var brushAt = (Func<Vector2, bool>)brushMethod.CreateDelegate(typeof(Func<Vector2, bool>), terrain);
                int count = 0;
                foreach (var cell in ground.cellBounds.allPositionsWithin)
                {
                    var point = (Vector2)ground.GetCellCenterWorld(cell);
                    if (!brushAt(point)) continue;
                    Require(map.정적통행가능(point), $"Brush blocks travel on seed {seed} at {cell}");
                    count++;
                }
                Require(count >= 275, $"Expanded brush coverage for seed {seed}: {count}");

                var generatedResources = (자원지점[])terrainType.GetProperty("자원들", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(terrain);
                var rules = new 전장규칙(generatedResources, map, starts, 왕직업.지휘관, 왕직업.아처, seed);
                for (int team = 0; team < 2; team++)
                {
                    var hall = rules.상태.대상들[전장규칙.회관번호(team)];
                    Require((bool)canBuild.Invoke(map, new object[] { hall.위치 })
                        && map.정적통행가능(rules.상태.대상들[전장규칙.왕번호(team)].위치), $"Open starting area for team {team} on seed {seed}");
                }
                Debug.Log($"Seed {seed} brush coverage passed. {count} walkable brush tiles and both starting areas clear.");
                return;
            }
            if (resourceOnly)
            {
                CheckResourceCollision(map, resources, terrain, terrainType);
                return;
            }
            var edgeTexture = Resources.Load<Texture2D>("grass-dirt-edges");
            var dirtTiles = Field<TileBase[]>("흙타일");
            var edgeCells = new List<Vector3Int>();
            foreach (var cell in ground.cellBounds.allPositionsWithin)
                if (ground.GetSprite(cell)?.texture == edgeTexture) edgeCells.Add(cell);
            Require(edgeTexture != null && edgeCells.Count > 0, "Grass-dirt transitions appear in Main");
            Require(edgeCells.All(cell => !originalGroundBounds.Contains(cell)), "Transitions affect only expanded ground");
            Require(edgeCells.All(cell => Enumerable.Range(-1, 3).Any(y => Enumerable.Range(-1, 3).Any(x =>
                dirtTiles.Contains(ground.GetTile(cell + new Vector3Int(x, y, 0)))))), "Transitions stay beside dirt");
            var originalRoad = ground.transform.Find("흙길 가장자리").GetComponent<SpriteRenderer>().sprite.texture;
            int mirroredEdges = 0;
            foreach (var cell in overlay.cellBounds.allPositionsWithin)
            {
                if (overlay.GetSprite(cell)?.texture != originalRoad) continue;
                var transform = overlay.GetTransformMatrix(cell);
                Require(!originalGroundBounds.Contains(cell) && (transform.m00 < 0 || transform.m11 < 0),
                    "Authored road edges are reflected only on expanded ground");
                mirroredEdges++;
            }
            Require(mirroredEdges > 0, "Expanded roads reuse the original diagonal artwork");
            var shoreTexture = Resources.Load<Texture2D>("island-shore");
            Require(shoreTexture != null, "Island shoreline art is imported");
            var shoreMasks = new HashSet<Rect>();
            var shoreVariants = new HashSet<int>();
            bool shoreLand = false, shoreSea = false;
            foreach (var cell in shore.cellBounds.allPositionsWithin)
            {
                var sprite = shore.GetSprite(cell);
                if (sprite?.texture != shoreTexture || sprite.rect.x == 168 && sprite.rect.y % 48 == 0) continue;
                shoreMasks.Add(sprite.rect);
                shoreVariants.Add((int)sprite.rect.y / 48);
                if (map.정적통행가능(ground.GetCellCenterWorld(cell))) shoreLand = true;
                else shoreSea = true;
            }
            Require(shoreMasks.Count >= 8 && shoreVariants.Count == 4 && shoreLand && shoreSea,
                "All four shoreline variants span both sides of the coast");
            Require(map.전장범위.size == new Vector2(136, 88), "Expanded map size");
            var outerForest = new Vector3Int(-42, 14, 0);
            var forestPosition = (Vector2)ground.GetCellCenterWorld(outerForest);
            var path = new List<Vector2>();
            Vector2 Center(Vector3Int cell) => ground.GetCellCenterWorld(cell);
            Require(tree != null && !map.정적통행가능(forestPosition)
                && !(bool)canBuild.Invoke(map, new object[] { forestPosition }), "Outer forest blocks travel and construction");
            var forest = new HashSet<Vector3Int>();
            var brush = new List<Vector3Int>();
            foreach (var cell in overlay.cellBounds.allPositionsWithin)
            {
                var position = Center(cell);
                if (!(bool)concealed.Invoke(terrain, new object[] { position })) continue;
                if (map.정적통행가능(position)) brush.Add(cell);
                else forest.Add(cell);
            }
            Require(brush.Count >= 275, $"Expanded fixed-layout brush coverage: {brush.Count}");
            CheckBrushVisibility(terrain, terrainType, ground, overlay, brush, forestPosition);
            CheckVegetationLineOfSight(terrain, ground, brush);
            CheckVegetationLineOfSight(terrain, ground, forest);
            CheckBrushOrder(map, resources, starts, ground, brush);
            Debug.Log($"Brush visibility and tile opacity checks passed. {brush.Count} walkable brush tiles.");
            if (brushOnly) return;
            CheckResourceCollision(map, resources, terrain, terrainType);
            var forestTrees = overlay.GetComponentsInChildren<SpriteRenderer>()
                .ToDictionary(renderer => ground.WorldToCell(renderer.transform.position));
            Require(forest.Contains(outerForest) && forest.Count >= 40 && forest.SetEquals(forestTrees.Keys)
                && forestTrees.Values.All(renderer => renderer.sprite == tree.sprite), "A tree covers every blocked forest cell");
            var frontTree = forestTrees[outerForest + Vector3Int.down];
            var backTree = forestTrees[outerForest];
            Require(frontTree.transform.localScale.x > backTree.transform.localScale.x
                && frontTree.sortingOrder > backTree.sortingOrder, "The lower forest row is larger and renders in front");
            float betweenTrees = (frontTree.transform.position.y + backTree.transform.position.y) * .5f;
            int unitOrder = (int)terrainType.GetMethod("깊이순서", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { betweenTrees });
            Require(frontTree.sortingLayerID == Field<SpriteRenderer[]>("슬롯")[0].sortingLayerID
                && backTree.sortingOrder < unitOrder && unitOrder < frontTree.sortingOrder,
                "A unit between forest rows renders in front of the upper tree and behind the lower tree");

            bool checkedCrossing = false;
            foreach (var cell in forest)
            {
                foreach (var direction in new[] { Vector3Int.right, Vector3Int.up })
                {
                    var start = Center(cell - direction);
                    if (!map.정적통행가능(start)) continue;
                    for (int distance = 1; distance < 4; distance++)
                    {
                        var end = Center(cell + direction * distance);
                        if (!map.정적통행가능(end)) continue;
                        map.구하기(start, end, path);
                        if (path.Count == 0 || path[path.Count - 1] != end) continue;
                        Require(path.All(map.정적통행가능) && path.Any(point =>
                            direction == Vector3Int.up ? point.x != start.x : point.y != start.y), "Path detours around forest");
                        Require(map.방향이동(start, Center(cell)) == start, "Direct movement stops at the forest edge");
                        Require((bool)leapCrossesForest.Invoke(terrain, new object[] { start, end })
                            && (bool)leapCrossesForest.Invoke(terrain, new object[] { end, start }), "Leaps cannot cross the forest in either direction");
                        Require(!(bool)leapCrossesForest.Invoke(terrain, new object[] { start, path[0] }), "A forest-free trajectory is allowed");
                        checkedCrossing = true;
                        break;
                    }
                    if (checkedCrossing) break;
                }
                if (checkedCrossing) break;
            }
            Require(checkedCrossing, "An accessible forest crossing shorter than a full leap exists on Main");

            var halls = new HashSet<Vector2>();
            var opponentsByHall = new Dictionary<Vector2, HashSet<Vector2>>();
            var quadrantPairs = new HashSet<(int, int)>();
            int Quadrant(Vector2 point) => (point.x > 0 ? 1 : 0) + (point.y > 0 ? 2 : 0);
            float nearestTrial = float.PositiveInfinity;
            float nearestOpponent = float.PositiveInfinity;
            int sameQuadrant = 0;
            var random = new System.Random(42815);
            const int samples = 512;
            for (int i = 0; i < samples; i++)
            {
                var navigation = (격자길찾기)constructor.Invoke(arguments);
                var rules = new 전장규칙(resources, navigation, starts, 왕직업.지휘관, 왕직업.아처, random.Next());
                rules.시련배치(markers);
                var state = rules.상태;
                Require(state.시련들.Length == markers.Length, $"Six trials in layout {i}");
                var firstHall = state.대상들[전장규칙.회관번호(0)].위치;
                var secondHall = state.대상들[전장규칙.회관번호(1)].위치;
                int firstQuadrant = Quadrant(firstHall), secondQuadrant = Quadrant(secondHall);
                float hallDistance = Vector2.Distance(firstHall, secondHall);
                Require(hallDistance >= 38, $"Halls stay separated in layout {i}");
                nearestOpponent = Mathf.Min(nearestOpponent, hallDistance);
                if (firstQuadrant == secondQuadrant) sameQuadrant++;
                quadrantPairs.Add((Mathf.Min(firstQuadrant, secondQuadrant), Mathf.Max(firstQuadrant, secondQuadrant)));
                for (int team = 0; team < 2; team++)
                {
                    var hall = team == 0 ? firstHall : secondHall;
                    var opponent = team == 0 ? secondHall : firstHall;
                    var king = state.대상들[전장규칙.왕번호(team)].위치;
                    var worker = state.대상들[전장규칙.왕번호(team) + 6].위치;
                    halls.Add(hall);
                    if (!opponentsByHall.TryGetValue(hall, out var opponents))
                        opponentsByHall.Add(hall, opponents = new HashSet<Vector2>());
                    opponents.Add(opponent);
                    Require((bool)canBuild.Invoke(navigation, new object[] { hall }) &&
                        navigation.정적통행가능(king) && navigation.정적통행가능(worker), $"Valid team {team} start in layout {i}");
                    foreach (var trial in state.시련들)
                    {
                        float distance = Vector2.Distance(hall, trial.위치);
                        nearestTrial = Mathf.Min(nearestTrial, distance);
                        Require(distance >= 전장규칙.회관과시련간격, $"Trial clear of team {team} hall in layout {i}");
                        navigation.구하기(king, trial.위치, path);
                        Require(path.Count > 0 && path[path.Count - 1] == trial.위치, $"Trial reachable by team {team} in layout {i}");
                    }
                }
                for (int a = 0; a < state.시련들.Length; a++)
                for (int b = 0; b < a; b++)
                    Require(Vector2.Distance(state.시련들[a].위치, state.시련들[b].위치) >= 전장규칙.시련간격, $"Trial separation in layout {i}");
            }
            Require(halls.Count >= 150, "Hall placements vary over the expanded search area");
            Require(sameQuadrant >= samples / 32, "Halls can share a quadrant when far enough apart");
            Require(halls.Any(hall => Mathf.Abs(hall.x) < 14), "Hall candidates include valid central terrain");
            int mostOpponents = opponentsByHall.Values.Max(opponents => opponents.Count);
            Require(mostOpponents >= 3, "The same hall position can face multiple opponent positions");
            Debug.Log($"Battlefield Layout passed. {samples} layouts, {halls.Count} hall positions, up to {mostOpponents} " +
                $"opponent locations for the same hall, {quadrantPairs.Count} quadrant pairs, " +
                $"{sameQuadrant} same-quadrant layouts, nearest opponent {nearestOpponent:F2} cells, " +
                $"nearest trial {nearestTrial:F2} cells.");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    static void CheckBrushVisibility(IDisposable terrain, Type terrainType, Tilemap ground, Tilemap overlay,
        List<Vector3Int> brush, Vector2 forestPosition)
    {
        Vector2 Center(Vector3Int cell) => ground.GetCellCenterWorld(cell);
        var nearby = brush.SelectMany(cell => new[] { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down }
                .Select(direction => (King: cell, Enemy: cell + direction, Outside: cell - direction)))
            .First(cells => brush.Contains(cells.Enemy) && !brush.Contains(cells.Outside));
        var distant = brush.First(cell => Vector2.Distance(Center(cell), Center(nearby.King)) > 5);
        var king = new 전장대상 { 팀 = 0, 위치 = Center(nearby.Outside), 체력 = 100 };
        var enemy = new 전장대상 { 팀 = 1, 위치 = Center(nearby.Enemy), 체력 = 100 };
        var state = new 전장상태 { 대상들 = new 전장대상[전장규칙.왕번호(1) + 1] };
        state.대상들[전장규칙.왕번호(0)] = king;
        state.대상들[전장규칙.왕번호(1)] = enemy;
        const BindingFlags staticMethods = BindingFlags.Static | BindingFlags.NonPublic;
        var visible = typeof(전장규칙).GetMethod("전투대상보임", staticMethods);
        var revealCenter = typeof(전장규칙).GetMethod("수풀시야중심", staticMethods);
        var fade = terrainType.GetMethod("수풀투명도갱신", BindingFlags.Instance | BindingFlags.NonPublic);
        bool EnemyVisible()
        {
            state.시간 += .11f;
            return (bool)visible.Invoke(null, new object[] { state, terrain, 0, enemy });
        }
        void UpdateOpacity(float dt) => fade.Invoke(terrain, new[] { revealCenter.Invoke(null, new object[] { state, terrain, 0 }), dt });

        Require(!EnemyVisible(), "An observer outside brush cannot reveal nearby brush");
        king.위치 = Center(nearby.King);
        Require(EnemyVisible(), "A living king in brush reveals the nearby enemy");
        UpdateOpacity(.05f);
        float fadingAlpha = overlay.GetColor(nearby.Enemy).a;
        UpdateOpacity(.2f);
        float revealedAlpha = overlay.GetColor(nearby.Enemy).a;
        Require(revealedAlpha > 0 && revealedAlpha < fadingAlpha && fadingAlpha < 1 && overlay.GetColor(distant).a == 1,
            "Nearby brush fades to partial opacity while distant brush stays opaque");

        enemy.위치 = Center(distant);
        Require(!EnemyVisible(), "Distant brush conceals its enemy");
        enemy.위치 = forestPosition;
        Require(!EnemyVisible(), "Forest keeps its existing concealment");
        enemy.위치 = Center(nearby.Enemy);
        king.체력 = 0;
        UpdateOpacity(.2f);
        Require(!EnemyVisible() && overlay.GetColor(nearby.Enemy).a == 1, "Death restores brush concealment and opacity");

        king.체력 = 100;
        king.위치 = new Vector2(100, 100);
        enemy.위치 = king.위치 + Vector2.right * 2.5f;
        state.지대들.Add(new 스킬지대 { 종류 = 지대종류.수풀, 위치 = king.위치, 반경 = 1 });
        state.지대들.Add(new 스킬지대 { 종류 = 지대종류.수풀, 위치 = enemy.위치, 반경 = 1 });
        Require(EnemyVisible(), "Separate skill bushes reveal at the inclusive radius");
        enemy.위치 += Vector2.right * .05f;
        Require(!EnemyVisible(), "Skill bush beyond the reveal radius stays concealed");
        state.지대들.Add(new 스킬지대 { 종류 = 지대종류.시야, 위치 = enemy.위치, 반경 = 1 });
        Require(EnemyVisible(), "Scouting still reveals an enemy in distant brush");
    }

    static void CheckVegetationLineOfSight(IDisposable terrain, Tilemap ground, IEnumerable<Vector3Int> vegetation)
    {
        var cover = new HashSet<Vector3Int>(vegetation);
        var concealed = terrain.GetType().GetMethod("은신지형인가");
        Vector2 Center(Vector3Int cell) => ground.GetCellCenterWorld(cell);
        bool OpenGround(Vector3Int cell) => ground.HasTile(cell) && !(bool)concealed.Invoke(terrain, new object[] { Center(cell) });
        var crossing = cover.SelectMany(cell => new[] { Vector3Int.right, Vector3Int.up }.Select(direction => (cell, direction)))
            .Where(line => OpenGround(line.cell - line.direction))
            .Select(line => (From: line.cell - line.direction, To: Enumerable.Range(1, 4)
                .Select(distance => line.cell + line.direction * distance).FirstOrDefault(cell => !cover.Contains(cell))))
            .First(line => line.To != default && OpenGround(line.To));
        var observer = new 전장대상 { 팀 = 0, 위치 = Center(crossing.From), 체력 = 100 };
        var enemy = new 전장대상 { 팀 = 1, 위치 = Center(crossing.To), 체력 = 100 };
        var ally = new 전장대상 { 팀 = 0, 위치 = enemy.위치, 체력 = 0 };
        var state = new 전장상태 { 대상들 = new[] { observer, enemy, ally }, 지도시드 = -1 };
        var visible = typeof(전장규칙).GetMethod("전투대상보임", BindingFlags.Static | BindingFlags.NonPublic);
        bool EnemyVisible() => (bool)visible.Invoke(null, new object[] { state, terrain, 0, enemy });
        Require(!EnemyVisible(), "An enemy at open ground across vegetation cannot be targeted");
        enemy.종류 = 대상종류.회관;
        Require(EnemyVisible(), "A building across vegetation stays visible and targetable");
        enemy.종류 = 대상종류.지뢰;
        Require(!EnemyVisible(), "An enemy land mine still requires scouting");
        enemy.종류 = 대상종류.왕;
        ally.체력 = 100;
        state.시간 += .11f;
        Require(EnemyVisible(), "An ally across vegetation restores enemy visibility and targeting");
    }

    static void CheckBrushOrder(격자길찾기 map, 자원지점[] resources, Vector2[] starts, Tilemap ground, List<Vector3Int> brush)
    {
        var cells = new HashSet<Vector3Int>(brush);
        var pool = brush.First(cell => cells.Contains(cell + Vector3Int.left) && cells.Contains(cell + Vector3Int.right));
        Vector2 point = ground.GetCellCenterWorld(pool);
        var rules = new 전장규칙(resources, map, starts, 왕직업.지휘관, 왕직업.지휘관, 123);
        int[] selection = Enumerable.Range(전장규칙.병사시작칸, 3).ToArray();
        foreach (int slot in selection)
            rules.상태.대상들[slot] = new 전장대상
            {
                팀 = 0, 종류 = 대상종류.병사, 위치 = point, 체력 = 100, 최대체력 = 100
            };
        rules.명령(0, new 전장명령 { 종류 = 명령종류.부대이동, 위치 = point, 부대 = selection });
        var units = selection.Select(slot => rules.상태.대상들[slot]).ToArray();
        Require(units.Select(unit => unit.목적지).Distinct().Count() == units.Length
            && units.All(unit => cells.Contains(ground.WorldToCell(unit.목적지))), "The group gets distinct positions inside the clicked brush");
        for (int i = 0; i < 40; i++) rules.진행(.05f, false);
        Require(units.All(unit => !unit.이동중 && (unit.위치 - unit.목적지).sqrMagnitude < .001f),
            "The group reaches and holds its brush positions");
        var positions = units.Select(unit => unit.위치).ToArray();
        for (int i = 0; i < 40; i++) rules.진행(.05f, false);
        Require(units.Select(unit => unit.위치).SequenceEqual(positions), "Waiting units do not circle or get pushed off their positions");
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
