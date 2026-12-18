using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KelimeZirvesi.Core;
using Xunit;

public class CoreTests
{
    static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "../../../../../src/data");
    static CoreTests() { Levels.Source = l => { var f = Path.Combine(DataDir, $"levels-{l}.json"); return File.Exists(f) ? File.ReadAllText(f) : null; }; }

    static LevelData L(string[] letters, string[] words, string[] bonus = null, int hearts = 3) =>
        new LevelData { id = 1, letters = letters, words = words, bonus = bonus ?? new string[0], hearts = hearts, freeHints = 1, difficulty = "easy" };

    [Fact] public void TurkishCasing()
    {
        Assert.Equal("ıiçşğöü", TextUtil.Normalize("IİÇŞĞÖÜ", Lang.tr));
        Assert.Equal("İIÇ", TextUtil.Upper("iıç", Lang.tr));
        Assert.Equal("kale", TextUtil.Normalize("Kâle!", Lang.tr));
        Assert.Equal("ii", TextUtil.Normalize("II", Lang.en));
        Assert.Equal("über", TextUtil.Normalize("Über", Lang.de));
        Assert.Equal("cafe", TextUtil.Normalize("café", Lang.fr));
    }

    [Fact] public void CanFormRespectsCounts()
    {
        Assert.True(TextUtil.CanForm("ana", new[] { "a", "n", "a", "m" }));
        Assert.False(TextUtil.CanForm("anna", new[] { "a", "n", "a", "m" }));
    }

    [Fact] public void SubmitKindsAndClimbing()
    {
        var g = new LadderGame(L(new[] { "a", "a", "n", "m" }, new[] { "ama", "ana", "aman" }, new[] { "nam" }), Lang.tr);
        Assert.Equal(SubmitKind.Short, g.Submit("am").kind);
        var r = g.Submit("ANA");
        Assert.Equal(SubmitKind.Target, r.kind); Assert.Equal(-1, r.climbTo);   // rung 0 still missing
        r = g.Submit("ama");
        Assert.Equal(1, r.climbTo); Assert.Equal(-1, r.climbFrom);
        Assert.Equal(SubmitKind.Already, g.Submit("ama").kind);
        Assert.Equal(SubmitKind.Bonus, g.Submit("nam").kind);
        Assert.Equal(SubmitKind.AlreadyBonus, g.Submit("nam").kind);
        var w = g.Submit("mmm");
        Assert.Equal(SubmitKind.Wrong, w.kind); Assert.Equal(2, w.heartsLeft);
        r = g.Submit("aman");
        Assert.True(r.complete); Assert.Equal(2, g.Stars());
    }

    [Fact] public void FailsWhenHeartsRunOut()
    {
        var g = new LadderGame(L(new[] { "a", "n", "m" }, new[] { "ama", "nam" }, hearts: 1), Lang.tr);
        var r = g.Submit("mmn");
        Assert.True(r.failed); Assert.True(g.Failed);
        g.AddHearts(1); Assert.False(g.Failed);
    }

    [Fact] public void HintsAndJokers()
    {
        var g = new LadderGame(L(new[] { "k", "i", "m", "i" }, new[] { "kim", "iki" }), Lang.tr);
        Assert.Equal(0, g.RevealFirst().pos);
        Assert.Null(g.RevealFirst());
        var s = g.Suggest(); Assert.Equal("i", s.letter); Assert.Equal(1, s.wheelSlot);
        Assert.Equal(1, g.RevealLetter().pos);
        var last = g.RevealLetter(); Assert.NotNull(last.solved); Assert.Equal(0, last.solved.climbTo);
        var p = g.PlaceLetter("k"); Assert.Equal(1, p.index); Assert.Equal(1, p.pos);
        Assert.Null(g.PlaceLetter("z"));
        Assert.Equal(1, g.Stars());
        Assert.True(g.AutoComplete().complete);
    }

    [Fact] public void JokerPlacementMatchesWeb()
    {
        var j = LadderGame.Jokers(new[] { "ile", "bile", "beli", "bel" }, 1);
        Assert.Equal(new[] { 1, 3 }, j.Select(x => x.Key));
        Assert.Equal("b", j[0].Value); Assert.Equal("b", j[1].Value);
    }

    [Fact] public void AllShippedLevelsAreValid()
    {
        foreach (var lang in TextUtil.Langs)
        {
            var set = Levels.Get(lang);
            Assert.Equal(60, set.Count);
            foreach (var lv in set) Assert.Empty(Levels.Validate(lv));
        }
    }

    [Fact] public void WorldOf() { Assert.Equal(0, Levels.WorldOf(12)); Assert.Equal(1, Levels.WorldOf(13)); Assert.Equal(4, Levels.WorldOf(999)); }

    [Fact] public void QuestsAreDeterministicAndDistinct()
    {
        var a = Progression.QuestsFor("2026-12-18"); var b = Progression.QuestsFor("2026-12-18");
        Assert.Equal(3, a.Count);
        Assert.Equal(a.Select(q => q.kind), b.Select(q => q.kind));
        Assert.Equal(3, a.Select(q => q.kind).Distinct().Count());
    }

    [Fact] public void SaveRoundTripAndTransferCode()
    {
        var st = new SaveStore(new MemoryStorage());
        var rw = new Rewards(st);
        rw.WordFound("kim", Lang.tr);
        var (coins, first) = rw.LevelComplete(Lang.tr, 1, 3, 3);
        Assert.True(first); Assert.Equal(10 + 12 + 15, coins);
        Assert.Equal(2, st.Unlocked());
        string code = st.ExportCode();
        var other = new SaveStore(new MemoryStorage());
        Assert.True(other.ImportCode(code));
        Assert.Equal(st.Data.coins, other.Data.coins);
        Assert.Equal(3, other.StarsOf(1));
        Assert.Contains("kim", other.Data.collection[Lang.tr]);
        Assert.Contains("first_step", other.Data.achievements);
        Assert.False(other.ImportCode("KZ1.bad.e30="));
    }

    [Fact] public void ReadsWebSave()
    {
        string web = "{\"v\":1,\"lang\":\"en\",\"uiLang\":\"de\",\"coins\":321,\"stars\":{\"de\":{\"1\":2,\"2\":3}},\"owned\":[\"outfit_blue\"],\"equipped\":{\"outfit\":\"outfit_blue\"},\"bestTimes\":{\"de:1\":12345}}";
        var s = SaveData.FromJson(web);
        Assert.Equal(Lang.de, s.lang); Assert.Equal(321, s.coins);
        Assert.Equal(3, s.stars[Lang.de][2]);
        Assert.Contains("outfit_blue", s.owned); Assert.Contains("outfit_red", s.owned);
        Assert.Equal("outfit_blue", s.equipped[Category.outfit]);
        Assert.Equal("gear_axe", s.equipped[Category.gear]);
        Assert.Equal(12345, s.bestTimes["de:1"]);
    }

    [Fact] public void ChecksumMatchesWeb() => Assert.Equal("m3bicr", SaveStore.Checksum("hello"));

    [Fact] public void LoginStreak()
    {
        var now = new DateTime(2026, 12, 18);
        Progression.Now = () => now;
        try
        {
            var st = new SaveStore(new MemoryStorage()); var rw = new Rewards(st);
            Assert.Equal(0, rw.LoginAvailable()); Assert.Equal(25, rw.ClaimLogin()); Assert.Equal(-1, rw.LoginAvailable());
            now = now.AddDays(1); Assert.Equal(1, rw.LoginAvailable()); Assert.Equal(40, rw.ClaimLogin());
            now = now.AddDays(3); Assert.Equal(0, rw.LoginAvailable());
        }
        finally { Progression.Now = () => DateTime.Now; }
    }

    [Fact] public void ClassicLadderOneLetterSteps()
    {
        var dict = new HashSet<string> { "kal", "bal", "bel", "bey", "kel", "kev" };
        var c = new ClassicLadder("kal", "bey", Lang.tr, dict);
        Assert.Equal(3, c.Par);                      // kal→bal→bel→bey
        Assert.Equal(StepResult.NotOneLetter, c.Step("bey"));
        Assert.Equal(StepResult.NotAWord, c.Step("kaz"));
        Assert.Equal(StepResult.Ok, c.Step("KEL"));
        Assert.Equal("bel", c.HintNext());
        Assert.Equal(StepResult.Ok, c.Step("bel"));
        Assert.Equal(StepResult.AlreadyUsed, c.Step("kel"));
        Assert.Equal(StepResult.Solved, c.Step("bey"));
        Assert.Null(ClassicLadder.Solve("kal", "xyz", dict));
    }

    [Fact] public void WheelDragBacktrackAndSubmit()
    {
        var w = new WheelInput(new[] { "k", "a", "l", "e" });
        Assert.Equal(WheelChange.Added, w.Press(0));
        Assert.Equal(WheelChange.Added, w.Move(1));
        Assert.Equal(WheelChange.None, w.Move(1));          // still on the same tile
        Assert.Equal(WheelChange.Added, w.Move(2));
        Assert.Equal(WheelChange.None, w.Move(0));          // used letter, not the previous one
        Assert.Equal(WheelChange.Removed, w.Move(1));       // slide back undoes "l"
        Assert.Equal("ka", w.Word);
        Assert.Equal(WheelChange.Added, w.Move(2));
        Assert.Equal("kal", w.Release());
        Assert.Empty(w.Path);
        Assert.Null(w.Release());
    }

    [Fact] public void WheelTapEntry()
    {
        var w = new WheelInput(new[] { "k", "a", "l" });
        w.Press(0); Assert.Null(w.Release());               // tap keeps the letter
        Assert.True(w.Tapping);
        w.Press(1); w.Release(); w.Press(2); w.Release();
        Assert.Equal("kal", w.Word);
        Assert.Equal(WheelChange.Removed, w.Press(2));      // tapping the last letter removes it
        Assert.Null(w.Release());
        Assert.Equal("ka", w.Word);
        Assert.Equal(WheelChange.None, w.Press(0));         // already used
        Assert.Equal("ka", w.SubmitTap());
        Assert.False(w.Tapping);
        // a drag that starts in tap mode submits the whole word
        w.Press(2); w.Release(); w.Press(1); w.Move(0);
        Assert.Equal("lak", w.Release());
    }

    [Fact] public void WheelShuffleKeepsLettersAndMapping()
    {
        var src = new[] { "a", "b", "c", "d", "e" };
        var w = new WheelInput(src);
        w.Press(0);
        w.Shuffle(new Random(7));
        Assert.Empty(w.Path);
        Assert.NotEqual(string.Join("", src), string.Join("", w.Letters));
        Assert.Equal(src.OrderBy(x => x), w.Letters.OrderBy(x => x));
        for (int slot = 0; slot < 5; slot++) Assert.Equal(src[w.Order[slot]], w.Letters[slot]);
        Assert.Equal("d", w.Letters[w.SlotOfOriginal(3)]);
        var same = new WheelInput(new[] { "a", "a", "a" });
        same.Shuffle(new Random(1));                          // nothing to change, must not hang
        Assert.Equal("aaa", string.Join("", same.Letters));
    }

    [Fact] public void WheelGeometry()
    {
        for (int n = 3; n <= 7; n++)
        {
            WheelInput.Metrics(600, n, out float ring, out float tile);
            WheelInput.SlotPosition(0, n, ring, out float x0, out float y0);
            WheelInput.SlotPosition(1, n, ring, out float x1, out float y1);
            Assert.True(Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) > tile, $"tiles overlap at {n}");
            Assert.True(ring + tile / 2 <= 300, $"tile leaves the wheel at {n}");
            for (int i = 0; i < n; i++)
            {
                WheelInput.SlotPosition(i, n, ring, out float x, out float y);
                Assert.Equal(i, WheelInput.HitTest(x + 3, y - 3, n, ring, tile * 0.42f));
            }
            Assert.Equal(-1, WheelInput.HitTest(0, 0, n, ring, tile * 0.42f));   // centre is empty
        }
        WheelInput.SlotPosition(0, 4, 100, out float tx, out float ty);
        Assert.True(Math.Abs(tx) < 1e-3 && Math.Abs(ty + 100) < 1e-3);           // slot 0 at the top
    }

    [Fact] public void UnityLevelCopiesMatchWebData()
    {
        string res = Path.Combine(DataDir, "../../unity/Assets/KelimeZirvesi/Resources/Levels");
        foreach (var l in TextUtil.Langs)
            Assert.Equal(File.ReadAllText(Path.Combine(DataDir, $"levels-{l}.json")), File.ReadAllText(Path.Combine(res, $"levels-{l}.json")));
    }

    [Fact] public void InterfaceStringsInAllLanguages()
    {
        string dir = Path.Combine(DataDir, "../../unity/Assets/KelimeZirvesi/Resources/Strings");
        Strings.Source = l => File.ReadAllText(Path.Combine(dir, $"strings-{l}.json"));
        Assert.Equal("Bölüm", Strings.Get(Lang.tr, "level"));
        Assert.Equal("Kolay", Strings.Get(Lang.tr, "diff.easy"));
        Strings.Ui = Lang.tr;
        Assert.Equal("Bonus kelime! +2", Strings.Fmt("bonus", 2));
        Assert.Equal(5, Strings.Array("worlds").Length);
        Assert.Equal("missing.key", Strings.Get("missing.key"));
        foreach (var l in TextUtil.Langs)
            foreach (var k in new[] { "level", "shuffle", "hint", "tooShort", "already", "wrong", "bonus", "complete", "next", "failed", "tryAgain" })
                Assert.NotEqual(k, Strings.Get(l, k));
    }
}
