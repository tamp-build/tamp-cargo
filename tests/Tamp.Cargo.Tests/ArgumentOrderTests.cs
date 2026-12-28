using Xunit;

namespace Tamp.Cargo.Tests;

/// <summary>
/// The full argument list of every verb with every common flag set (#20). Cargo reads what stands
/// before <c>--</c>; the program it starts (test or bench binary, rustc, rustfmt, the user's
/// binary) gets what stands after it.
/// </summary>
public sealed class ArgumentOrderTests
{
    private const string Triple = "x86_64-pc-windows-msvc";

    private static readonly string[] CommonFlags =
    [
        "--manifest-path", "app/Cargo.toml", "--target", Triple, "-v", "--quiet",
        "--color", "always", "--frozen", "--locked", "--offline",
    ];

    private static Tool FakeTool() => new(AbsolutePath.Create("/fake/cargo"));

    private static T SetEveryCommonFlag<T>(T s) where T : CargoSettingsBase => s
        .SetManifestPath("app/Cargo.toml")
        .SetTarget(Triple)
        .SetVerbosity(1)
        .SetQuiet()
        .SetForceColor()
        .SetFrozen()
        .SetLocked()
        .SetOffline();

    // ---- Every common flag, on the verbs that pass arguments through ----

    [Fact]
    public void Test_Emits_Common_Flags_Before_The_Separator()
    {
        var plan = Cargo.Test(FakeTool(), s => SetEveryCommonFlag(s)
            .SetWorkspace()
            .SetTestNameFilter("my_test")
            .AddTestArgs("--nocapture", "--test-threads=1"));
        Assert.Equal(
            ["test", "--workspace", "my_test", .. CommonFlags, "--", "--nocapture", "--test-threads=1"],
            plan.Arguments);
    }

    [Fact]
    public void Clippy_Emits_Common_Flags_Before_The_Separator()
    {
        var plan = Cargo.Clippy(FakeTool(), s => SetEveryCommonFlag(s)
            .SetWorkspace()
            .SetFix()
            .SetAllowDirty()
            .SetDenyWarnings()
            .AddLint("-A")
            .AddLint("clippy::module_name_repetitions"));
        Assert.Equal(
            ["clippy", "--workspace", "--fix", "--allow-dirty", .. CommonFlags,
             "--", "-D", "warnings", "-A", "clippy::module_name_repetitions"],
            plan.Arguments);
    }

    [Fact]
    public void Run_Emits_Common_Flags_Before_The_Separator()
    {
        var plan = Cargo.Run_(FakeTool(), s => SetEveryCommonFlag(s)
            .SetRelease()
            .SetBin("service")
            .AddProgramArgs("--port", "3738"));
        Assert.Equal(
            ["run", "--release", "--bin", "service", .. CommonFlags, "--", "--port", "3738"],
            plan.Arguments);
    }

    [Fact]
    public void Bench_Emits_Common_Flags_Before_The_Separator()
    {
        var plan = Cargo.Bench(FakeTool(), s => SetEveryCommonFlag(s)
            .SetNameFilter("my_bench")
            .AddBenchArg("--save-baseline")
            .AddBenchArg("main"));
        Assert.Equal(
            ["bench", "my_bench", .. CommonFlags, "--", "--save-baseline", "main"],
            plan.Arguments);
    }

    // `cargo fmt` rejects --color ("unexpected argument '--color' found"); rustfmt accepts it.
    [Fact]
    public void Fmt_Emits_Common_Flags_Before_The_Separator_And_Color_After_It()
    {
        var plan = Cargo.Fmt(FakeTool(), s => SetEveryCommonFlag(s).SetAll().SetCheck());
        Assert.Equal(
            ["fmt", "--all", "--manifest-path", "app/Cargo.toml", "--target", Triple, "-v", "--quiet",
             "--frozen", "--locked", "--offline", "--", "--check", "--color", "always"],
            plan.Arguments);
    }

    [Fact]
    public void Fmt_Sends_Color_To_Rustfmt_Without_Check_Too()
    {
        var plan = Cargo.Fmt(FakeTool(), s => s.SetForceColor());
        Assert.Equal(["fmt", "--", "--color", "always"], plan.Arguments);
    }

    // ---- The four calls in the issue ----

    [Fact]
    public void Clippy_Locked_With_DenyWarnings()
    {
        var plan = Cargo.Clippy(FakeTool(), s => s.SetWorkspace().SetAllTargets().SetDenyWarnings().SetLocked());
        Assert.Equal(["clippy", "--workspace", "--all-targets", "--locked", "--", "-D", "warnings"], plan.Arguments);
    }

    [Fact]
    public void Test_Locked_With_TestArgs()
    {
        var plan = Cargo.Test(FakeTool(), s => s.SetLocked().AddTestArgs("--nocapture"));
        Assert.Equal(["test", "--locked", "--", "--nocapture"], plan.Arguments);
    }

    [Fact]
    public void Run_Target_With_ProgramArgs()
    {
        var plan = Cargo.Run_(FakeTool(), s => s.SetTarget(Triple).AddProgramArgs("--port", "3738"));
        Assert.Equal(["run", "--target", Triple, "--", "--port", "3738"], plan.Arguments);
    }

    [Fact]
    public void Fmt_ManifestPath_With_Check()
    {
        var plan = Cargo.Fmt(FakeTool(), s => s.SetCheck().SetManifestPath("src-tauri/Cargo.toml"));
        Assert.Equal(["fmt", "--manifest-path", "src-tauri/Cargo.toml", "--", "--check"], plan.Arguments);
    }

    // ---- No separator when there is nothing to pass through ----

    public static TheoryData<string, CommandPlan> PlansWithoutPassthrough() => new()
    {
        { "build", Cargo.Build(FakeTool(), s => SetEveryCommonFlag(s)) },
        { "test", Cargo.Test(FakeTool(), s => SetEveryCommonFlag(s)) },
        { "check", Cargo.Check(FakeTool(), s => SetEveryCommonFlag(s)) },
        { "clippy", Cargo.Clippy(FakeTool(), s => SetEveryCommonFlag(s)) },
        { "run", Cargo.Run_(FakeTool(), s => SetEveryCommonFlag(s)) },
        { "bench", Cargo.Bench(FakeTool(), s => SetEveryCommonFlag(s)) },
        { "doc", Cargo.Doc(FakeTool(), s => SetEveryCommonFlag(s)) },
    };

    [Theory]
    [MemberData(nameof(PlansWithoutPassthrough), DisableDiscoveryEnumeration = true)]
    public void No_Separator_Without_Passthrough_Arguments(string verb, CommandPlan plan)
        => Assert.Equal([verb, .. CommonFlags], plan.Arguments);

    [Fact]
    public void Update_Emits_Common_Flags_And_No_Separator()
    {
        var plan = Cargo.Update(FakeTool(), s => s
            .AddPackage("serde")
            .SetDryRun()
            .SetManifestPath("app/Cargo.toml")
            .SetLocked());
        Assert.Equal(["update", "-p", "serde", "--dry-run", "--manifest-path", "app/Cargo.toml", "--locked"], plan.Arguments);
    }

    [Fact]
    public void Raw_Keeps_The_Callers_Order()
    {
        var plan = Cargo.Raw(FakeTool(), "run", "--config", "build.jobs=2", "--locked", "--", "--port", "1");
        Assert.Equal(["run", "--config", "build.jobs=2", "--locked", "--", "--port", "1"], plan.Arguments);
    }

    [Fact]
    public void Object_Init_Settings_Emit_The_Same_Order()
    {
        var plan = Cargo.Run_(FakeTool(), new CargoRunSettings { Locked = true, ProgramArgs = { "--port", "3738" } });
        Assert.Equal(["run", "--locked", "--", "--port", "3738"], plan.Arguments);
    }
}
