using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// Isolated simulation fixtures on the authored Main terrain; no scene objects created.
public static class FacilityChecks
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly List<string> results = new();
    static void Require(bool ok, string why) { if (!ok) throw new Exception(why); }
    static object Field(object o, string name) => o.GetType().GetField(name, Private).GetValue(o);
    static void Check(string name, Action action) { action(); results.Add("PASS " + name); }

    [MenuItem("DivineWar/Validation/Facilities")]
    public static void Run()
    {
        results.Clear();
        try
        {
            Check("Residents cannot skip soldier training at either specialized school", () => {
                foreach (bool archer in new[] { false, true })
                {
                    var f = new Fixture(); int school = f.School(archer);
                    var worker = f.Unit(6, 0, f.Entry);
                    int[] before = (int[])f.State.진영들[0].재화.Clone();
                    f.Train(school, 6); f.Step(2.2f);
                    Require(worker.생존 && worker.종류 == 대상종류.주민 && worker.훈련소 < 0
                        && f.State.진영들[0].훈련대기인원 == 0
                        && 전장규칙.수량(f.State, 0, 대상종류.병사) == 0
                        && before.SequenceEqual(f.State.진영들[0].재화), "Resident skipped normal soldier training");
                }
            });
            foreach (bool archer in new[] { false, true })
            {
                Check((archer ? "Archer" : "Bruiser") + " requires resident to soldier to specialist progression", () => {
                    var f = new Fixture(); int school = f.School(archer); f.Unit(6, 0, f.Entry);
                    f.Place(4, 0, 대상종류.훈련소, f.Entry + Vector2.up, 320);
                    f.Train(4, 6); f.Step(6.1f);
                    var soldier = f.State.대상들[전장규칙.병사시작칸];
                    Require(soldier is { 생존: true, 종류: 대상종류.병사, 병과: 병과.일반 }, "Normal school did not produce a normal soldier");
                    f.Train(school, 전장규칙.병사시작칸); f.Step(2.1f);
                    Require(f.State.대상들[전장규칙.병사시작칸].병과 == (archer ? 병과.아처 : 병과.브루저), "Soldier did not specialize");
                });
                Check((archer ? "Archer" : "Bruiser") + " intelligence-adjusted duration, new health, duplicate prevention", () => {
                    var f = new Fixture(); var school = f.School(archer); var worker = f.Unit(전장규칙.병사시작칸, 0, f.Entry, true);
                    worker.체력 = 52.5f;
                    f.Train(school, 전장규칙.병사시작칸, 전장규칙.병사시작칸); f.Step(1.75f);
                    Require(worker.생존 && worker.훈련남음 > 0 && f.State.진영들[0].훈련대기인원 == 1, "Early conversion or duplicate queue");
                    f.Step(.2f);
                    var soldier = f.State.대상들[전장규칙.병사시작칸];
                    Require(!worker.생존 && soldier != null && soldier.병과 == (archer ? 병과.아처 : 병과.브루저), "Wrong trained class");
                    var stats = 전장규칙.능력치(soldier);
                    Require(stats.힘 >= 7 && stats.민첩 >= 6 && soldier.최대체력 == (archer ? 160 : 300)
                        && Mathf.Abs(soldier.체력 / soldier.최대체력 - .5f) < .001f, "Missing stats or damage ratio changed");
                    f.Train(school, 전장규칙.병사시작칸); Require(soldier.훈련소 < 0, "Repeated upgrade allowed");
                });
            }
            Check("Active training rejects move/attack/gather; destroyed school releases and refunds", () => {
                var f = new Fixture(); int school = f.School(true); var worker = f.Unit(전장규칙.병사시작칸, 0, f.Entry, true);
                f.Train(school, 전장규칙.병사시작칸); f.Step(.1f);
                f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.부대이동, 위치 = f.Entry + Vector2.right * 4, 부대 = new[] { 전장규칙.병사시작칸 } });
                f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.공격, 값 = 전장규칙.왕번호(1), 부대 = new[] { 전장규칙.병사시작칸 } });
                f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.채집, 값 = 0, 부대 = new[] { 전장규칙.병사시작칸 } });
                Require(worker.훈련소 == school && !worker.이동중, "Active trainee accepted command");
                f.State.대상들[school].체력 = 0; f.Step(.05f);
                Require(worker.생존 && worker.훈련소 < 0 && worker.훈련남음 == 0 && f.State.진영들[0].재화[0] == 100000, "Destroyed school lost unit or reservation");
            });
            Check("Existing soldier upgrades in its own slot at full army capacity", () => {
                var f = new Fixture(); int school = f.School(false);
                for (int i = 0; i < 전장규칙.병력제한; i++) f.Unit(전장규칙.병사시작칸 + i, 0, f.Entry + Vector2.right * 5, true);
                f.State.대상들[전장규칙.병사시작칸].위치 = f.Entry;
                f.Train(school, 전장규칙.병사시작칸); f.Step(2.1f);
                Require(f.State.대상들[전장규칙.병사시작칸].병과 == 병과.브루저 && 전장규칙.수량(f.State, 0, 대상종류.병사) == 48, "Upgrade consumed additional army capacity");
            });
            Check("Enemy and unfinished schools reject orders without charge", () => {
                var f = new Fixture(); int school = f.School(true); f.Unit(전장규칙.병사시작칸, 0, f.Entry, true);
                f.State.대상들[school].팀 = 1; f.Train(school, 전장규칙.병사시작칸);
                f.State.대상들[school].팀 = 0; f.State.대상들[school].완공대기 = 1; f.Train(school, 전장규칙.병사시작칸);
                Require(f.State.진영들[0].훈련대기인원 == 0 && f.State.진영들[0].재화[0] == 100000, "Invalid school took payment");
            });
            Check("Tower stations exactly one archer, costs 80 wood, finishes and fires delayed arrows", () => {
                var f = new Fixture(); var p = f.BuildPoint(전장규칙.브루저건설);
                f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.건설, 값 = 전장규칙.타워건설, 위치 = p });
                Require(전장규칙.수량(f.State, 0, 대상종류.아처타워) == 0, "Tower without archer");
                var a = f.Unit(전장규칙.병사시작칸, 0, f.Entry, true); a.병과 = 병과.아처;
                var b = f.Unit(전장규칙.병사시작칸 + 1, 0, f.Entry, true); b.병과 = 병과.아처;
                f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.건설, 값 = 전장규칙.타워건설, 위치 = p });
                var tower = f.State.대상들[전장규칙.시설시작(0) + 4];
                Require(tower != null && !a.생존 && b.생존 && f.State.진영들[0].재화[0] == 99920, "Wrong tower materials");
                f.Step(6.1f); Require(tower.완공대기 <= 0, "Tower never completed");
                var enemy = f.Unit(전장규칙.왕번호(1) + 6, 1, p + Vector2.right * 3); enemy.속박 = 99;
                f.Step(.05f); Require(tower.공격순번 > 0 && enemy.체력 == 65, "No windup or instant damage");
                f.Step(.7f); Require(enemy.체력 < 65, "Tower arrow never hit");
            });
            Check("Demolishing a tower returns its original archer once, including during construction", () => {
                var f = new Fixture();
                int archerSlot = 전장규칙.병사시작칸;
                var archer = f.Unit(archerSlot, 0, f.Entry, true);
                archer.병과 = 병과.아처; archer.체력 = 73; archer.힘 = 19;
                int soldierId = archer.병사번호;
                var p = f.BuildPoint(전장규칙.타워건설);
                int towerSlot = 전장규칙.시설시작(0) + 4;
                f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.건설, 값 = 전장규칙.타워건설, 위치 = p });
                var tower = f.State.대상들[towerSlot];
                Require(tower.완공대기 > 0 && archer.타워주둔 && !archer.생존 && archer.체력 == 73, "Archer was not stationed");
                var clientArcher = JsonUtility.FromJson<전장대상>(JsonUtility.ToJson(archer));
                Require(clientArcher.타워주둔 && !clientArcher.생존, "Stationed archer was visible in the client snapshot");

                var demolish = new 전장명령 { 종류 = 명령종류.건물철거, 값 = towerSlot, 위치 = p, 건물번호 = tower.건물번호 };
                f.Rules.명령(1, demolish);
                Require(tower.생존 && archer.타워주둔, "Enemy demolished the tower");
                f.Rules.명령(0, demolish);
                f.Rules.명령(0, demolish);
                Require(!tower.생존 && archer.생존 && f.State.대상들[archerSlot] == archer
                        && archer.병사번호 == soldierId && archer.병과 == 병과.아처
                        && archer.체력 == 73 && archer.힘 == 19 && archer.위치 == p && f.CanWalk(p)
                        && f.State.진영들[0].재화[0] == 99920
                        && 전장규칙.수량(f.State, 0, 대상종류.병사) == 1,
                    "Demolition failed to return the original archer exactly once");
            });
            Check("Tower reserves the archer slot at army cap until demolition or enemy destruction", () => {
                var f = new Fixture();
                const int first = 전장규칙.병사시작칸;
                for (int i = 0; i < 전장규칙.병력제한; i++) f.Unit(first + i, 0, f.Entry, true);
                var archer = f.State.대상들[first];
                archer.병과 = 병과.아처;
                var p = f.BuildPoint(전장규칙.타워건설);
                int towerSlot = 전장규칙.시설시작(0) + 4;
                var build = new 전장명령 { 종류 = 명령종류.건설, 값 = 전장규칙.타워건설, 위치 = p };
                f.Rules.명령(0, build);
                var tower = f.State.대상들[towerSlot];
                var empty = typeof(전장규칙).GetMethod("빈칸", BindingFlags.Static | BindingFlags.NonPublic);
                int EmptySlot() => (int)empty.Invoke(null, new object[] { f.State, 0, 대상종류.병사 });
                Require(EmptySlot() < 0 && 전장규칙.수량(f.State, 0, 대상종류.병사) == 47,
                    "Garrison slot was available to another recruit");
                f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.건물철거, 값 = towerSlot, 위치 = p, 건물번호 = tower.건물번호 });
                Require(archer.생존 && 전장규칙.수량(f.State, 0, 대상종류.병사) == 48, "Full army could not recover its garrison");
                f.Rules.명령(0, build);
                typeof(전장규칙).GetMethod("피해", Private).Invoke(f.Rules, new object[] { towerSlot, 1000f, 1 });
                Require(!archer.생존 && !archer.타워주둔 && EmptySlot() == first,
                    "Enemy destruction returned the archer or left a blocked soldier slot");
            });
            Check("Mine is walkable, ignores allies, triggers once and damages enemies in radius", () => {
                var f = new Fixture(); var mine = f.Place(전장규칙.시설시작(0) + 8, 0, 대상종류.지뢰, f.Entry, 90);
                var ally = f.Unit(6, 0, f.Entry); f.Step(.05f); Require(mine.생존 && f.CanWalk(f.Entry), "Mine blocked ground or triggered on ally");
                var enemy = f.Unit(전장규칙.왕번호(1) + 6, 1, f.Entry + Vector2.right * .4f); enemy.속박 = 99;
                f.Step(.05f); Require(!mine.생존 && Mathf.Approximately(enemy.체력, 8.75f) && ally.체력 == 65, "Mine damage/ownership failed");
            });
            Check("Pads launch allies with a sound and can chain on landing", () => {
                var f = new Fixture(); var p = f.Entry;
                f.Place(전장규칙.시설시작(0) + 16, 0, 대상종류.점프패드, p, 90);
                var ally = f.Unit(6, 0, p); ally.시선 = Vector2.right;
                var enemy = f.Unit(전장규칙.왕번호(1) + 6, 1, p + Vector2.up * .2f); enemy.속박 = 99;
                f.Step(.05f);
                Require(ally.도약대기 > 0 && ally.도약시간 > 0 && ally.도약출발 == p && f.CanWalk(ally.위치), "Invalid pad landing/arc");
                Require(enemy.도약대기 == 0 && (ally.위치 - p).magnitude >= 1, "Pad launched enemy or failed to move ally");
                var firstLanding = ally.위치;
                Require(f.State.지대들.Any(zone => zone.소리 == 전투소리.점프패드발동 && zone.위치 == p),
                    "Pad launch did not emit sound");
                f.Place(전장규칙.시설시작(0) + 17, 0, 대상종류.점프패드, firstLanding, 90);
                f.Step(.1f);
                Require(ally.위치 == firstLanding && ally.도약출발 == p, "Second pad fired before landing");
                f.Step(.45f);
                Require(ally.도약출발 == firstLanding && ally.도약시간 > 0, "Second pad could not launch on landing");
            });
            Check("Facility snapshot preserves specialization, lock and leap", () => {
                var f = new Fixture(); var u = f.Unit(6, 0, f.Entry); u.병과 = 병과.아처; u.훈련남음 = 1.5f; u.도약시간 = .3f;
                string json = JsonUtility.ToJson(f.State);
                byte[] data = 전장상태압축.포장(json);
                var copy = JsonUtility.FromJson<전장상태>(전장상태압축.풀기(data, System.Text.Encoding.UTF8.GetByteCount(json)));
                Require(copy.대상들[6].병과 == 병과.아처 && copy.대상들[6].훈련남음 == 1.5f && copy.대상들[6].도약시간 == .3f, "Missing snapshot fields");
            });
            Check("The host's walk animation advances locally and after a snapshot", () => {
                var f = new Fixture();
                f.State.진영들[0].직업 = 왕직업.지휘관;
                var empty = Array.FindIndex(f.State.대상들, unit => unit == null);
                Require(empty > 0, "Expected an unused unit slot");
                var json = JsonUtility.ToJson(f.State);
                var received = JsonUtility.FromJson<전장상태>(json);
                var placeholder = received.대상들[empty];
                Require(f.State.대상들[empty] is { 생존: false, 종류: 대상종류.왕, 팀: 0 }
                    && placeholder is { 생존: false, 종류: 대상종류.왕, 팀: 0 },
                    "Expected empty-slot placeholders on both the authority and the observer");
                var game = UnityEngine.Object.FindFirstObjectByType<신들의전쟁>();
                var gameType = typeof(신들의전쟁);
                var currentState = gameType.GetField("상태", Private);
                var currentRules = gameType.GetField("규칙", Private);
                var audio = gameType.GetField("효과음재생기", Private);
                var savedState = currentState.GetValue(game);
                var savedRules = currentRules.GetValue(game);
                var savedAudio = audio.GetValue(game);
                var states = (Array)Field(game, "왕그림들");
                var original = states.GetValue(0);
                var displayed = original.GetType().GetField("표시중");
                int kingSlot = 전장규칙.왕번호(0);
                var renderer = ((SpriteRenderer[])Field(game, "슬롯"))[kingSlot];
                var originalSprite = renderer.sprite;
                var walk = 왕외형목록.가져오기().전용외형(왕직업.지휘관).이동;
                var hide = gameType.GetMethod("왕그림숨김", Private);
                var draw = gameType.GetMethod("왕그림갱신", Private);
                try
                {
                    audio.SetValue(game, null);
                    foreach (bool host in new[] { true, false })
                    {
                        var view = host ? f.State : received;
                        var king = view.대상들[kingSlot];
                        currentState.SetValue(game, view);
                        currentRules.SetValue(game, host ? f.Rules : null);
                        hide.Invoke(game, new object[] { kingSlot, king });
                        Require(!(bool)displayed.GetValue(states.GetValue(0)), "Hiding the real king did not reset its animation");
                        var drawn = new HashSet<Sprite>();
                        for (int frame = 0; frame < 15; frame++)
                        {
                            king.위치 += Vector2.right * .08f;
                            draw.Invoke(game, new object[] { king, renderer, Vector2.zero, .04f });
                            if (walk.Contains(renderer.sprite)) drawn.Add(renderer.sprite);
                            hide.Invoke(game, new object[] { empty, view.대상들[empty] });
                        }
                        Require(drawn.Count > 1, $"Host walk frames did not advance in {(host ? "host" : "guest")} view");
                    }
                }
                finally
                {
                    states.SetValue(original, 0);
                    renderer.sprite = originalSprite;
                    audio.SetValue(game, savedAudio);
                    currentRules.SetValue(game, savedRules);
                    currentState.SetValue(game, savedState);
                }
            });
            int deepMiningStart = 전장규칙.천막시작칸 - 12;
            Check("Sawmill construction, settlement, limits and demolition", () =>
                ResourceEconomy(0, 대상종류.제재소, 0, 10, 2, 3, deepMiningStart - 2));
            int miningStart = 전장규칙.채굴시설시작칸;
            Check("Quarry construction, settlement, limits and demolition", () =>
                ResourceEconomy(전장규칙.채석장건설, 대상종류.채석장, 1, 8, miningStart, miningStart + 1, miningStart + 2));
            Check("Copper mine construction, settlement, limits and demolition", () =>
                ResourceEconomy(전장규칙.구리광산건설, 대상종류.구리광산, 2, 5, miningStart + 3, miningStart + 4, miningStart + 5));
            Check("Iron mine construction, settlement, limits and demolition", () =>
                ResourceEconomy(전장규칙.철광산건설, 대상종류.철광산, 3, 4, deepMiningStart, deepMiningStart + 1, deepMiningStart + 2));
            Check("Mineral extractor construction, settlement, limits and demolition", () =>
                ResourceEconomy(전장규칙.미네랄채굴장건설, 대상종류.미네랄채굴장, 4, 2, deepMiningStart + 3, deepMiningStart + 4, deepMiningStart + 5));
            Check("Tents hide nearby allies after completion, reveal on approach, and cap construction at three", () => {
                var f = new Fixture();
                const int kind = 전장규칙.천막건설;
                var firstPoint = f.BuildPoint(kind);
                void Build(Vector2 point) => f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.건설, 값 = kind, 위치 = point });
                Build(firstPoint);
                var tent = f.State.대상들[전장규칙.천막시작칸];
                Require(tent is { 종류: 대상종류.천막, 건물: true, 완공대기: > 0 }, "Tent did not reserve its building slot");
                var ally = f.Unit(6, 0, firstPoint + Vector2.up);
                var observer = f.Unit(전장규칙.왕번호(1) + 6, 1, firstPoint + Vector2.up * 4);
                var visible = typeof(전장규칙).GetMethod("전투대상보임", BindingFlags.Static | BindingFlags.NonPublic);
                bool Visible(전장대상 target, int team = 1) => (bool)visible.Invoke(null, new object[] { f.State, null, team, target });
                Require(Visible(ally), "An unfinished tent provided concealment");
                f.Step(6.1f);
                ally.위치 = firstPoint + Vector2.up;
                observer.위치 = firstPoint + Vector2.up * 4;
                Require(tent.완공대기 <= 0 && !Visible(ally) && Visible(ally, 0) && Visible(tent),
                    "A finished tent must hide allies from enemies while keeping the tent and friendly units visible");
                observer.위치 = firstPoint + Vector2.up * 3.5f;
                Require(Visible(ally), "A nearby enemy did not reveal the sheltered ally");
                observer.위치 = firstPoint + Vector2.up * 4;
                Require(!Visible(ally), "The ally did not hide again when the observer left");
                ally.위치 = firstPoint + Vector2.up * 2.1f;
                Require(Visible(ally), "Tent hid an ally outside its radius");
                ally.위치 = firstPoint + Vector2.up;
                tent.체력 = 0;
                Require(Visible(ally), "Destroyed tent continued to hide allies");

                for (int i = 0; i < 3; i++) Build(f.BuildPoint(kind));
                Require(전장규칙.건설수량(f.State, 0, kind) == 3, "Expected three tents after reusing the destroyed slot");
                int[] balance = (int[])f.State.진영들[0].재화.Clone();
                Build(firstPoint + Vector2.right);
                Require(전장규칙.건설수량(f.State, 0, kind) == 3 && balance.SequenceEqual(f.State.진영들[0].재화),
                    "A fourth tent was built or charged");
            });
            Check("Scene references, directional art and authored menu entries", () => {
                var game = UnityEngine.Object.FindFirstObjectByType<신들의전쟁>();
                var slots = (SpriteRenderer[])Field(game, "시설슬롯");
                Require(slots.Length == 48 && slots.All(s => s != null && s.sprite != null) && slots.Distinct().Count() == 48, "Authored facilities missing");
                Require(((Sprite[])Field(game, "시설그림")).Length == 80 && ((Sprite[])Field(game, "병과그림")).Length == 32, "Directional art incomplete");
                Require(Resources.LoadAll<Sprite>("Buildings/specialist_motion").Length == 32 * 19, "Specialist motion frames missing");
                Require(Field(game, "점프패드효과음") is AudioClip clip && clip != null, "Jump pad audio clip missing");
                var buttons = (메뉴버튼[])Field(game, "시설버튼");
                Require(buttons.Length == 5 && buttons.All(b => b != null && b.onClick.GetPersistentEventCount() == 0), "Menu miswired");
                var miningSlots = (SpriteRenderer[])Field(game, "채굴시설슬롯");
                string[] spriteNames = { "mining_000", "mining_016", "deep_mining_000", "deep_mining_016",
                    "mining_008", "mining_024", "deep_mining_008", "deep_mining_024" };
                Require(miningSlots.Length == 24 && miningSlots.Distinct().Count() == 24
                    && miningSlots.Select((slot, i) => slot != null && !slot.enabled && slot.sprite != null
                        && slot.sprite.name == spriteNames[i / 3]).All(valid => valid), "Authored mine slots are incomplete");
                var sawmills = (SpriteRenderer[])Field(game, "추가제재소슬롯");
                var original = (SpriteRenderer[])Field(game, "슬롯");
                Require(sawmills.Length == 2 && sawmills.Distinct().Count() == 2
                    && sawmills.Select((slot, team) => slot != null && !slot.enabled && slot.sprite != null
                        && slot.sprite == original[전장규칙.왕번호(team) + 2].sprite).All(valid => valid), "Additional sawmill slots are incomplete");
                var miningSprites = Resources.LoadAll<Sprite>("Buildings/mining");
                var deepMiningSprites = Resources.LoadAll<Sprite>("Buildings/deep_mining");
                Require(miningSprites.Length == 32 && deepMiningSprites.Length == 32
                    && miningSprites.Concat(deepMiningSprites).All(s => s.pixelsPerUnit == 48f && s.texture.filterMode == FilterMode.Point),
                    "Mining sprites were not imported with building settings");
                var miningButtons = (메뉴버튼[])Field(game, "채굴시설버튼");
                var menu = (GameObject)Field(game, "건축목록");
                Require(miningButtons.Length == 4 && miningButtons.Select((button, i) => button != null
                    && button.transform.parent == menu.transform && button.onClick.GetPersistentEventCount() == 0
                    && button.transform.Find("건물 그림")?.GetComponent<UnityEngine.UI.Image>()?.sprite?.name == spriteNames[i]).All(valid => valid),
                    "Mining buttons are missing, miswired, or use the wrong icon");
                var tents = (SpriteRenderer[])Field(game, "천막슬롯");
                var tentButton = (메뉴버튼)Field(game, "천막버튼");
                Require(tents.Length == 6 && tents.Distinct().Count() == 6 && tents.Select((slot, i) => slot != null
                    && !slot.enabled && slot.sprite?.name == $"tent_{i / 3}" && slot.sprite.pixelsPerUnit == 48f
                    && slot.sprite.texture.filterMode == FilterMode.Point).All(valid => valid), "Authored tent slots or imported art are incomplete");
                Require(tentButton != null && tentButton.transform.parent == menu.transform && tentButton.onClick.GetPersistentEventCount() == 0
                    && tentButton.transform.Find("건물 그림")?.GetComponent<UnityEngine.UI.Image>()?.sprite?.name == "tent_0",
                    "Tent button is not wired into the construction menu");
            });
            results.Add("ALL PASSED");
        }
        catch (Exception e) { results.Add("FAILED " + e); }
        Directory.CreateDirectory("Temp/FacilityWork"); File.WriteAllLines("Temp/FacilityWork/results.txt", results);
        Debug.Log(string.Join("\n", results));
    }

    static void ResourceEconomy(int kind, 대상종류 type, int resource, int payout, params int[] slots)
    {
        var f = new Fixture();
        var allies = f.State.진영들[0];
        var enemies = f.State.진영들[1];
        void Build(Vector2 p) => f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.건설, 값 = kind, 위치 = p });
        void Settle() { allies.제재시간 = 0; f.Rules.진행(0, false); }

        int[] balance = allies.재화.Zip(전장규칙.비용[kind], (available, cost) => available - cost * slots.Length).ToArray();
        var lastPoint = Vector2.zero;
        foreach (int slot in slots)
        {
            lastPoint = f.BuildPoint(kind);
            Build(lastPoint);
            Require(f.State.대상들[slot] is { 생존: true, 완공대기: > 0 } building && building.종류 == type
                && !f.CanWalk(lastPoint), "Resource building slot was not reserved during construction");
        }
        Require(balance.SequenceEqual(allies.재화), "Resource buildings did not charge each cost exactly once");
        Build(lastPoint);
        Require(전장규칙.건설수량(f.State, 0, kind) == 3 && 전장규칙.건설정원(f.State, 0, kind) == 3
            && balance.SequenceEqual(allies.재화), "Resource building limit allowed a fourth building or charged for it");

        int passive = resource == 0 ? 2 : resource == 1 ? 1 : 0;
        int maskShift = resource * slots.Length;
        int completedMask = ((1 << slots.Length) - 1) << maskShift;
        f.Step(5.5f);
        Settle();
        Require(allies.재화[resource] == balance[resource] + passive && allies.자원건물생산마스크 == 0,
            "Unfinished buildings produced resources or triggered an icon");
        f.Step(5.1f);
        int total = balance[resource] + passive * 2 + payout * slots.Length;
        Require(allies.재화[resource] == total && allies.제재시간 > 4.8f && enemies.재화[resource] == 100000,
            "Resource payout was early, missing, or went to the wrong team");
        Require(allies.자원건물생산순번 == 2 && allies.자원건물생산마스크 == completedMask && enemies.자원건물생산마스크 == 0,
            "Production icons did not match the buildings that paid out");

        string snapshot = JsonUtility.ToJson(f.State);
        byte[] compressed = 전장상태압축.포장(snapshot);
        var copy = JsonUtility.FromJson<전장상태>(전장상태압축.풀기(compressed, System.Text.Encoding.UTF8.GetByteCount(snapshot)));
        int last = slots[^1];
        Require(copy.대상들.Length == 전장규칙.전체칸 && copy.대상들[last].종류 == type
            && copy.진영들[0].재화[resource] == total, "Snapshot lost the expanded resource building slot or payout");
        Require(copy.진영들[0].자원건물생산순번 == 2 && copy.진영들[0].자원건물생산마스크 == completedMask,
            "Snapshot lost the resource building icon triggers");
        f.Rules.명령(0, new 전장명령 { 종류 = 명령종류.건물철거, 값 = last, 건물번호 = f.State.대상들[last].건물번호 });
        Settle();
        Require(f.CanWalk(lastPoint) && allies.재화[resource] == total + passive + payout * (slots.Length - 1),
            "Demolished resource building still produced or blocked navigation");
        Require(allies.자원건물생산순번 == 3 && allies.자원건물생산마스크 == (completedMask & ~(1 << (maskShift + slots.Length - 1))),
            "A demolished resource building triggered a production icon");
        Build(lastPoint);
        Require(f.State.대상들[last] is { 생존: true, 완공대기: > 0 }, "Demolished resource building slot was not reusable");
    }

    const string PreviewKey = "DivineWar.FacilityPreview";
    [MenuItem("DivineWar/Validation/Facility Regressions")]
    public static void Regressions()
    {
        Directory.CreateDirectory("Temp/FacilityWork");
        try
        {
            TrainingQueueChecks.Run();
            ArmySelectionChecks.Run();
            ClassCombatChecks.Run();
            File.WriteAllText("Temp/FacilityWork/regressions.txt", "Existing training, army selection, and class combat checks completed without exceptions. See each suite output in Console.\n");
        }
        catch (Exception e) { File.WriteAllText("Temp/FacilityWork/regressions.txt", "FAILED " + e); throw; }
    }
    [MenuItem("DivineWar/Facilities/Preview In Game")]
    public static void Preview()
    {
        if (EditorApplication.isPlaying || UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().isDirty)
            throw new Exception("Preview needs saved Edit Mode scene.");
        SessionState.SetBool(PreviewKey, true);
        EditorApplication.update -= PreviewTick; EditorApplication.update += PreviewTick;
        EditorApplication.isPaused = false;
        EditorApplication.isPlaying = true;
    }
    [InitializeOnLoadMethod]
    static void RestorePreview() { if (SessionState.GetBool(PreviewKey, false)) { EditorApplication.update -= PreviewTick; EditorApplication.update += PreviewTick; } }
    static void PreviewTick()
    {
        if (!EditorApplication.isPlaying || Time.timeSinceLevelLoad < 1) return;
        var game = UnityEngine.Object.FindFirstObjectByType<신들의전쟁>();
        if (game == null || Field(game, "규칙") is not 전장규칙 rules) return;
        SessionState.EraseBool(PreviewKey); EditorApplication.update -= PreviewTick;
        var state = rules.상태;
        Vector2 p = state.대상들[0].위치;
        var place = typeof(전장규칙).GetMethod("배치", Private);
        int[] offsets = { 0, 2, 4, 8, 16 };
        Vector2[] positions = { new(-4, 1), new(-.5f, 1), new(3, 1), new(-1.8f, -2), new(1.8f, -2) };
        for (int i = 0; i < 5; i++) place.Invoke(rules, new object[] { 전장규칙.시설시작(0) + offsets[i], 0, 전장규칙.시설종류(7 + i), p + positions[i], 320f });
        typeof(전장규칙).GetField("적명령시간", Private).SetValue(rules, 999f);
        typeof(신들의전쟁).GetField("자동추적", Private).SetValue(game, false);
        typeof(신들의전쟁).GetField("일시정지", Private).SetValue(game, true);
        var camera = (Camera)Field(game, "전장카메라");
        camera.transform.position = new Vector3(p.x, p.y + .5f, -10); camera.orthographicSize = 6;
        ((GameObject)Field(game, "건축목록")).SetActive(true);
        typeof(신들의전쟁).GetMethod("장면반영", Private).Invoke(game, new object[] { .016f });
        EditorApplication.isPaused = true;
        Debug.Log("Facility preview ready: authored slots, five buildings, new wood menu. Play Mode only; no scene changes saved.");
    }

    sealed class Fixture
    {
        public readonly 전장규칙 Rules;
        public 전장상태 State => Rules.상태;
        public readonly 격자길찾기 Nav;
        public readonly Vector2 Entry;
        readonly 자원지점[] resources;
        public Fixture()
        {
            var source = UnityEngine.Object.FindFirstObjectByType<신들의전쟁>();
            Nav = new 격자길찾기((Tilemap)Field(source, "바닥타일맵"), (Tilemap)Field(source, "장애물타일맵"));
            resources = (자원지점[])Field(source, "자원들");
            Rules = new 전장규칙(resources, Nav, Array.ConvertAll((Transform[])Field(source, "시작지점들"), t => (Vector2)t.position), 왕직업.수호자, 왕직업.수호자, 374);
            foreach (var t in State.진영들) { Array.Fill(t.재화, 100000); t.제재시간 = 99999; t.심부름 = 4; }
            foreach (var u in State.대상들) if (u != null) { u.표적 = -1; u.공격대기 = 999; if (u.종류 == 대상종류.주민) u.체력 = 0; }
            Entry = BuildPoint(전장규칙.브루저건설) + Vector2.down;
        }
        public Vector2 BuildPoint(int kind)
        {
            var hall = State.대상들[1].위치;
            for (int y = -5; y <= 5; y++) for (int x = -5; x <= 5; x++) {
                var p = hall + new Vector2(x, y);
                if (!CanWalk(p + Vector2.down) || !CanWalk(p + Vector2.down + Vector2.right * 4)) continue;
                object[] args = { State, Nav, resources, 0, kind, p, Vector2.zero };
                if ((bool)typeof(전장규칙).GetMethod("건설가능", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args)) return (Vector2)args[6];
            }
            throw new Exception("No fixture building point");
        }
        public bool CanWalk(Vector2 p) => (bool)typeof(격자길찾기).GetMethod("통행가능", Private, null, new[] { typeof(Vector2) }, null).Invoke(Nav, new object[] { p });
        public 전장대상 Place(int index, int team, 대상종류 kind, Vector2 p, float hp) => (전장대상)typeof(전장규칙).GetMethod("배치", Private).Invoke(Rules, new object[] { index, team, kind, p, hp });
        public 전장대상 Unit(int index, int team, Vector2 p, bool soldier = false) => Place(index, team, soldier ? 대상종류.병사 : 대상종류.주민, p, soldier ? 105 : 65);
        public int School(bool archer) { int index = 전장규칙.시설시작(0) + (archer ? 2 : 0); Place(index, 0, archer ? 대상종류.아처훈련소 : 대상종류.브루저훈련소, Entry + Vector2.up, 320); return index; }
        public void Train(int school, params int[] units) => Rules.명령(0, new 전장명령 { 종류 = 명령종류.주민훈련, 값 = school, 부대 = units });
        public void Step(float seconds) { for (int i = 0; i < Mathf.RoundToInt(seconds / .05f); i++) Rules.진행(.05f, false); }
    }
}
