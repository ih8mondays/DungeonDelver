using DungeonDelver.Core.Dto.AbilityDto;
using DungeonDelver.Core.Loading.Abilities;

namespace DungeonDelver.Tests;

public class AbilityCatalogTests {
    private static AbilityDto Basic(string id = "basic_attack", string name = "Basic Attack") =>
        new(id, name, 0, 100, 100, "icon", "sprite");

    public static AbilityCatalog SmallCatalog() => AbilityCatalog.Build([Basic()]);

    // The real godot/data/abilities.json, found by walking up from the test folder.
    public static AbilityCatalog RealCatalog() {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "godot", "data", "abilities.json")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var file = Path.Combine(dir!.FullName, "godot", "data", "abilities.json");
        return AbilityCatalog.FromJson(File.ReadAllText(file), Path.GetFileName(file));
    }

    private static IReadOnlyList<string> ProblemsOf(params AbilityDto[] abilities) =>
        Assert.Throws<InvalidAbilityCatalogException>(() => AbilityCatalog.Build(abilities)).Problems;

    // The shipped file loads (it also uses a // comment, so that is covered here), and it has the basic attack every creature uses.
    [Fact]
    public void RealFile_HasBasicAttack() {
        var catalog = RealCatalog();

        Assert.True(catalog.Contains("basic_attack"));
        Assert.Equal("Basic Attack", catalog.Create("basic_attack").Name);
    }

    // Create gives the stats from the file.
    [Fact]
    public void Create_BuildsAbilityFromTheEntry() {
        var catalog = AbilityCatalog.Build([new AbilityDto("smash", "Smash", 5, 50, 20, "i", "s")]);

        var ability = catalog.Create("smash");

        Assert.Equal("Smash", ability.Name);
        Assert.Equal(5, ability.BaseDamage);
        Assert.Equal(50, ability.AttackPowerScalingPercent);
        Assert.Equal(20, ability.ProcChancePercent);
    }

    // Every call builds a new object, so two creatures never share one.
    [Fact]
    public void Create_GivesAFreshAbilityEachTime() {
        var catalog = SmallCatalog();

        Assert.NotSame(catalog.Create("basic_attack"), catalog.Create("basic_attack"));
    }

    // Cases: not JSON, an empty list, required fields missing, an unknown field.
    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("""[ { "id": "a", "name": "A" } ]""")]   // required fields missing
    [InlineData("""[ { "id": "a", "name": "A", "baseDamage": 1, "attackPowerScalingPercent": 0, "procChancePercent": 0, "iconId": "i", "spriteId": "s", "extra": 1 } ]""")]
    public void BadJson_Throws(string json) {
        var ex = Assert.Throws<InvalidAbilityCatalogException>(() => AbilityCatalog.FromJson(json, "test.json"));
        Assert.Contains("test.json", ex.Message);
    }

    [Fact]
    public void DuplicateIdsAndNames_AreRejected() {
        var problems = ProblemsOf(Basic("x", "One"), Basic("x", "Two"), Basic("y", "One"));

        Assert.Contains(problems, p => p.Contains("id 'x'"));
        Assert.Contains(problems, p => p.Contains("name 'One'"));
    }

    [Fact]
    public void OutOfRangeNumbers_AreRejected() {
        var problems = ProblemsOf(new AbilityDto("a", "A", -1, 101, -5, "i", "s"));

        Assert.Contains(problems, p => p.Contains("BaseDamage"));
        Assert.Contains(problems, p => p.Contains("AttackPowerScalingPercent"));
        Assert.Contains(problems, p => p.Contains("ProcChancePercent"));
    }
}
