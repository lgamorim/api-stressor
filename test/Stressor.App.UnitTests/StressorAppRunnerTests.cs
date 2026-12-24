namespace Stressor.App.UnitTests;

using NSubstitute;
using Stressor.App;
using Stressor.Core;

public class StressorAppRunnerTests
{
    [Fact]
    public async Task Should_ReturnExitCodeZero_When_AllRequiredArgsWithSuccess()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var options = CreateOptions();
        var report = new SessionReport(options, [new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)], false);
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs());

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task Should_ReturnNonZeroExitCode_When_MissingUrl()
    {
        var exitCode = await new StressorAppRunner(CreateProvider()).RunAsync(
            ["--payload", "payload.json", "--requests", "1", "--interval", "1s"],
            TestCancellation.Token);

        Assert.NotEqual(0, exitCode);
    }

    [Fact]
    public async Task Should_ReturnNonZeroExitCode_When_MissingPayload()
    {
        var exitCode = await new StressorAppRunner(CreateProvider()).RunAsync(
            ["--url", "https://example.com", "--requests", "1", "--interval", "1s"],
            TestCancellation.Token);

        Assert.NotEqual(0, exitCode);
    }

    [Fact]
    public async Task Should_ReturnExitCodeZero_When_AllRequiredArgsWithoutCycles()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var options = CreateOptions();
        var report = new SessionReport(options, [new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)], false);
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(cycles: null));

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task Should_UsePost_When_MethodOmitted()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var options = callInfo.ArgAt<StressTestOptions>(0);
                Assert.Equal(HttpMethod.Post.Method, options.Method.Method);
                return new SessionReport(options, [], false);
            });

        await ExecuteWithRunner(stressTestRunner, CreateArgs(method: null));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Method == HttpMethod.Post),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindToPut_When_MethodPutCaseInsensitive()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(method: "put"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Method == HttpMethod.Put),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_InvalidMethod()
    {
        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            CreateArgs(method: "INVALID"));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_ReturnExitCodeTwo_When_CancelledSession()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var report = new SessionReport(CreateOptions(), [], true);
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs());

        Assert.Equal(2, exitCode);
    }

    [Fact]
    public async Task Should_WriteReportWithNonCancelledToken_When_SessionCancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var options = CreateOptions() with { ReportFilePath = "report.json" };
        var report = new SessionReport(options, [], true);

        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var deps = new SubstitutedAppDependencies(stressTestRunner);

        var exitCode = await StressorAppRunner.ExecuteAsync(options, cts.Token, deps.BuildProvider());

        Assert.Equal(2, exitCode);
        await deps.ReportWriter.Received(1).WriteAsync(
            Arg.Any<SessionReport>(),
            Arg.Is<string>(path => path == "report.json"),
            2,
            Arg.Any<string>(),
            Arg.Is<CancellationToken>(token => !token.IsCancellationRequested));
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_FailedRequests()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var options = CreateOptions();
        var report = new SessionReport(
            options,
            [new RequestOutcome(1, 1, false, false, 500, TimeSpan.Zero, "error")],
            false);
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs());

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_BindNullAuth_When_AuthOmitted()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(auth: null));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Auth == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindAuthValue_When_AuthProvided()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(auth: "Bearer secret-token"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Auth == "Bearer secret-token"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_WhitespaceAuth()
    {
        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            CreateArgs(auth: "   "));

        Assert.Equal(1, exitCode);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task Should_ReturnExitCodeZeroAndPrintUsageGuide_When_Help(string helpArg)
    {
        var originalOut = Console.Out;

        try
        {
            using var writer = new StringWriter();
            Console.SetOut(writer);

            var exitCode = await new StressorAppRunner(CreateProvider()).RunAsync([helpArg], TestCancellation.Token);

            Assert.Equal(0, exitCode);

            var output = writer.ToString();
            Assert.Contains("Stress tests an API endpoint.", output);
            Assert.Contains("--url", output);
            Assert.Contains("Examples:", output);
            Assert.Contains("Exit codes:", output);
            Assert.Contains("--cycles", output);
            Assert.Contains("--duration", output);
            Assert.Contains("--warmup", output);
            Assert.Contains("--progress", output);
            Assert.Contains("default: 1", output, StringComparison.OrdinalIgnoreCase);

            var lines = output.Split('\n');
            var cyclesLineIndex = Array.FindIndex(lines, line => line.Contains("--cycles", StringComparison.Ordinal));
            var cycleIntervalLineIndex = Array.FindIndex(lines, line => line.Contains("--cycle-interval", StringComparison.Ordinal));
            Assert.True(cyclesLineIndex >= 0);
            Assert.True(cycleIntervalLineIndex >= 0);
            Assert.Equal(cyclesLineIndex + 1, cycleIntervalLineIndex);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    [Fact]
    public async Task Should_NotRunStressTest_When_Help()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var originalOut = Console.Out;

        try
        {
            using var writer = new StringWriter();
            Console.SetOut(writer);

            await new StressorAppRunner(CreateProvider(stressTestRunner)).RunAsync(["--help"], TestCancellation.Token);
        }
        finally
        {
            Console.SetOut(originalOut);
        }

        await stressTestRunner.DidNotReceive().RunAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeZeroAndPrintVersion_When_Version()
    {
        var originalOut = Console.Out;

        try
        {
            using var writer = new StringWriter();
            Console.SetOut(writer);

            var exitCode = await new StressorAppRunner(CreateProvider()).RunAsync(["--version"], TestCancellation.Token);

            Assert.Equal(0, exitCode);
            Assert.Contains(StressorAppHelp.GetAppVersion(), writer.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    [Fact]
    public async Task Should_NotRunStressTest_When_Version()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var originalOut = Console.Out;

        try
        {
            using var writer = new StringWriter();
            Console.SetOut(writer);

            await new StressorAppRunner(CreateProvider(stressTestRunner)).RunAsync(["--version"], TestCancellation.Token);
        }
        finally
        {
            Console.SetOut(originalOut);
        }

        await stressTestRunner.DidNotReceive().RunAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindOff_When_VerboseOmitted()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs());

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Verbose == VerboseMode.Off),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindFailures_When_VerboseFailures()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(verbose: "failures"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Verbose == VerboseMode.Failures),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindFull_When_VerboseFull()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(verbose: "full"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Verbose == VerboseMode.Full),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindFailures_When_VerboseShortFlag()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs();
        args = [.. args, "-v", "failures"];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Verbose == VerboseMode.Failures),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ExitCodeUnchanged_When_VerboseFull()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var options = CreateOptions() with { Verbose = VerboseMode.Full };
        var report = new SessionReport(options, [new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)], false);
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(verbose: "full"));

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task Should_ReturnError_When_VerboseAlone()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var args = CreateArgs();
        args = [.. args, "--verbose"];

        var exitCode = await ExecuteWithRunner(stressTestRunner, args);

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnError_When_VerboseUnknown()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(verbose: "unknown"));

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnError_When_PrettyPrint()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var args = CreateArgs();
        args = [.. args, "--prettyprint"];

        var exitCode = await ExecuteWithRunner(stressTestRunner, args);

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("failures", VerboseMode.Failures)]
    [InlineData("FAILURES", VerboseMode.Failures)]
    [InlineData("full", VerboseMode.Full)]
    [InlineData("FULL", VerboseMode.Full)]
    public void Should_ParseKnownModes_When_TryParseVerboseMode(string value, VerboseMode expected)
    {
        Assert.True(StressTestOptionParser.TryParseVerboseMode(value, out var mode));
        Assert.Equal(expected, mode);
    }

    [Fact]
    public void Should_ReturnOff_When_Null()
    {
        Assert.True(StressTestOptionParser.TryParseVerboseMode(null, out var mode));
        Assert.Equal(VerboseMode.Off, mode);
    }

    [Fact]
    public void Should_ReturnFalse_When_Unknown()
    {
        Assert.False(StressTestOptionParser.TryParseVerboseMode("unknown", out _));
    }

    [Fact]
    public async Task Should_BindDefault100Seconds_When_TimeoutOmitted()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs());

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.RequestTimeout == TimeSpan.FromSeconds(100)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindParsedValue_When_TimeoutProvided()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs();
        args = [.. args, "--timeout", "30s"];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.RequestTimeout == TimeSpan.FromSeconds(30)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindParsedValue_When_TimeoutShortFlag()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs();
        args = [.. args, "-t", "30s"];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.RequestTimeout == TimeSpan.FromSeconds(30)),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("500ms", 500)]
    [InlineData("2.5s", 2500)]
    [InlineData("00:01:40", 100000)]
    public async Task Should_BindParsedValues_When_TimeoutFormats(string timeout, double expectedMilliseconds)
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs();
        args = [.. args, "--timeout", timeout];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.RequestTimeout == TimeSpan.FromMilliseconds(expectedMilliseconds)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindParsedValue_When_TimeoutGreaterThan100Seconds()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs();
        args = [.. args, "--timeout", "120s"];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.RequestTimeout == TimeSpan.FromSeconds(120)),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("0s")]
    [InlineData("0ms")]
    [InlineData("00:00:00")]
    public async Task Should_ReturnExitCodeOne_When_ZeroTimeout(string timeout)
    {
        var args = CreateArgs();
        args = [.. args, "--timeout", timeout];

        var exitCode = await ExecuteWithRunner(Substitute.For<IStressTestRunner>(), args);

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_InvalidTimeout()
    {
        var args = CreateArgs();
        args = [.. args, "--timeout", "invalid"];

        var exitCode = await ExecuteWithRunner(Substitute.For<IStressTestRunner>(), args);

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_BindZero_When_CycleIntervalOmitted()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs());

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.CycleInterval == TimeSpan.Zero),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindParsedValue_When_CycleIntervalProvided()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs();
        args = [.. args, "--cycle-interval", "30s"];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.CycleInterval == TimeSpan.FromSeconds(30)),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("500ms", 500)]
    [InlineData("2.5s", 2500)]
    [InlineData("00:00:30", 30000)]
    public async Task Should_BindParsedValues_When_CycleIntervalFormats(string cycleInterval, double expectedMilliseconds)
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs();
        args = [.. args, "--cycle-interval", cycleInterval];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.CycleInterval == TimeSpan.FromMilliseconds(expectedMilliseconds)),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("0s")]
    [InlineData("0ms")]
    [InlineData("00:00:00")]
    public async Task Should_BindZero_When_ZeroCycleInterval(string cycleInterval)
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs();
        args = [.. args, "--cycle-interval", cycleInterval];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.CycleInterval == TimeSpan.Zero),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("-1s")]
    public async Task Should_ReturnExitCodeOne_When_InvalidCycleInterval(string cycleInterval)
    {
        var args = CreateArgs();
        args = [.. args, "--cycle-interval", cycleInterval];

        var exitCode = await ExecuteWithRunner(Substitute.For<IStressTestRunner>(), args);

        Assert.Equal(1, exitCode);
    }

    [Theory]
    [InlineData("1s", 1000)]
    [InlineData("2.5s", 2500)]
    [InlineData("500ms", 500)]
    [InlineData("250ms", 250)]
    public void Should_ReturnTrue_When_TryParseIntervalValidValues(string value, double expectedMilliseconds)
    {
        Assert.True(StressTestOptionParser.TryParseInterval(value, out var interval));
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), interval);
    }

    [Theory]
    [InlineData("00:00:01", 1000)]
    [InlineData("00:00:00.500", 500)]
    public void Should_ReturnTrue_When_TimeSpanFormat(string value, double expectedMilliseconds)
    {
        Assert.True(StressTestOptionParser.TryParseInterval(value, out var interval));
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMilliseconds), interval);
    }

    [Theory]
    [InlineData("0s")]
    [InlineData("0ms")]
    [InlineData("00:00:00")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("ms")]
    [InlineData("s")]
    public void Should_ReturnFalse_When_TryParseIntervalInvalidValues(string value)
    {
        Assert.False(StressTestOptionParser.TryParseInterval(value, out _));
    }

    [Fact]
    public async Task Should_BindGentlePacing_When_LoadOmitted()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs());

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Load == LoadMode.GentlePacing),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindGentlePacing_When_LoadGentlePacing()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(load: "gentle-pacing"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Load == LoadMode.GentlePacing),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindFixedRate_When_LoadFixedRate()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(load: "fixed-rate"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Load == LoadMode.FixedRate),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindFixedRate_When_LoadShortFlag()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs();
        args = [.. args, "-l", "fixed-rate"];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Load == LoadMode.FixedRate),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_InvalidLoad()
    {
        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            CreateArgs(load: "burst"));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_UseOne_When_CyclesOmitted()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(cycles: null));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Cycles == 1),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindOne_When_CyclesExplicitOne()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(cycles: "1"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Cycles == 1),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindValue_When_CyclesExplicitMultiple()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(cycles: "60"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Cycles == 60),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindValue_When_CyclesShortForm()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs(cycles: null);
        args = [.. args, "-c", "5"];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Cycles == 5),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_CyclesZero()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(cycles: "0"));

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_CyclesNegative()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(cycles: "-1"));

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnNonZeroExitCode_When_CyclesNonNumeric()
    {
        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            CreateArgs(cycles: "abc"));

        Assert.NotEqual(0, exitCode);
    }

    [Fact]
    public async Task Should_BindProgress_When_ProgressExplicit()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(progress: true));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Progress),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindDryRun_When_DryRunExplicit()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(dryRun: true));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.DryRun),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_NotWriteReportFile_When_DryRunEnabled()
    {
        var reportPath = "report.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var deps = new SubstitutedAppDependencies(stressTestRunner);
        var exitCode = await new StressorAppRunner(deps.BuildProvider()).RunAsync(
            [.. CreateArgs(dryRun: true), "--report", reportPath],
            TestCancellation.Token);

        Assert.Equal(0, exitCode);
        await deps.ReportWriter.DidNotReceive().WriteAsync(
            Arg.Any<SessionReport>(),
            Arg.Any<string>(),
            Arg.Any<int>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindDuration_When_DurationExplicit()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(duration: "5m"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Duration == TimeSpan.FromMinutes(5)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindWarmup_When_WarmupExplicit()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(warmup: "30s"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Warmup == TimeSpan.FromSeconds(30)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Should_ReturnExitCodeZero_When_WarmupFailuresButMeasuredSucceeded()
    {
        var options = CreateOptions() with { Warmup = TimeSpan.FromSeconds(30) };
        var warmupSummary = new WarmupPhaseSummary(1, 0, 1, 0);
        var report = new SessionReport(
            options,
            [new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)],
            false,
            warmupSummary);

        Assert.Equal(0, StressorAppRunner.MapExitCode(report));
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_DurationAndCyclesBothSpecified()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();

        var exitCode = await ExecuteWithRunner(
            stressTestRunner,
            CreateArgs(cycles: "10", duration: "5m"));

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("gentle-pacing", LoadMode.GentlePacing)]
    [InlineData("GENTLE-PACING", LoadMode.GentlePacing)]
    [InlineData("fixed-rate", LoadMode.FixedRate)]
    [InlineData("Fixed-Rate", LoadMode.FixedRate)]
    [InlineData("batch", LoadMode.Batch)]
    [InlineData("BATCH", LoadMode.Batch)]
    public void Should_ReturnTrue_When_TryParseLoadModeValidValues(string value, LoadMode expected)
    {
        Assert.True(StressTestOptionParser.TryParseLoadMode(value, out var loadMode));
        Assert.Equal(expected, loadMode);
    }

    [Theory]
    [InlineData("burst")]
    [InlineData("")]
    [InlineData("fixed")]
    public void Should_ReturnFalse_When_TryParseLoadModeInvalidValues(string value)
    {
        Assert.False(StressTestOptionParser.TryParseLoadMode(value, out _));
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_InvalidInterval()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var args = CreateArgs();
        var intervalIndex = Array.IndexOf(args, "--interval");
        args[intervalIndex + 1] = "not-a-duration";

        var exitCode = await ExecuteWithRunner(stressTestRunner, args);

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Should_ReturnZero_When_AllSuccess()
    {
        var options = CreateOptions();
        var report = new SessionReport(
            options,
            [new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)],
            false);

        Assert.Equal(0, StressorAppRunner.MapExitCode(report));
    }

    [Fact]
    public void Should_ReturnOne_When_FailuresOnly()
    {
        var options = CreateOptions();
        var report = new SessionReport(
            options,
            [new RequestOutcome(1, 1, false, false, 500, TimeSpan.Zero, "error")],
            false);

        Assert.Equal(1, StressorAppRunner.MapExitCode(report));
    }

    [Fact]
    public void Should_ReturnTwo_When_CancelledWithFailures()
    {
        var options = CreateOptions();
        var report = new SessionReport(
            options,
            [
                new RequestOutcome(1, 1, false, false, 500, TimeSpan.Zero, "error"),
                new RequestOutcome(1, 2, false, true, null, TimeSpan.Zero, "cancelled")
            ],
            true);

        Assert.Equal(2, StressorAppRunner.MapExitCode(report));
    }

    [Fact]
    public async Task Should_ReturnExitCodeTwo_When_CancelledWithFailures()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var options = CreateOptions();
        var report = new SessionReport(
            options,
            [
                new RequestOutcome(1, 1, false, false, 500, TimeSpan.Zero, "error"),
                new RequestOutcome(1, 2, false, true, null, TimeSpan.Zero, "cancelled")
            ],
            true);
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs());

        Assert.Equal(2, exitCode);
    }

    [Fact]
    public async Task Should_BindBatchOne_When_BatchOmitted()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs());

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Batch == 1),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindValue_When_BatchExplicit()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(load: "batch", batch: "5", requests: "10"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Batch == 5 && o.Load == LoadMode.Batch),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindValue_When_BatchShortFlag()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs(load: "batch", requests: "10");
        args = [.. args, "-b", "5"];

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Batch == 5),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_BindBatchLoad_When_LoadBatch()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(stressTestRunner, CreateArgs(load: "batch", batch: "1"));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Load == LoadMode.Batch),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeZero_When_BatchOneWithGentlePacing()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(new SessionReport(CreateOptions(), [], false));

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(batch: "1"));

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_BatchGreaterThanOneWithoutBatchLoad()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(batch: "5", requests: "10"));

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_BatchGreaterThanOneWithFixedRate()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(load: "fixed-rate", batch: "5", requests: "10"));

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_BatchGreaterThanRequests()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(load: "batch", batch: "11", requests: "10"));

        Assert.Equal(1, exitCode);
        await stressTestRunner.DidNotReceive().RunAsync(
            Arg.Any<StressTestOptions>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeZero_When_BatchEqualToRequests()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(load: "batch", batch: "10", requests: "10"));

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_BatchZero()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(load: "batch", batch: "0"));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_BatchNegative()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();

        var exitCode = await ExecuteWithRunner(stressTestRunner, CreateArgs(load: "batch", batch: "-1"));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_ReturnNonZeroExitCode_When_BatchNonNumeric()
    {
        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            CreateArgs(load: "batch", batch: "abc"));

        Assert.NotEqual(0, exitCode);
    }

    [Fact]
    public async Task Should_ReturnExitCodeZero_When_BatchLoadWithZeroInterval()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs(load: "batch", batch: "5", requests: "10");
        var intervalIndex = Array.IndexOf(args, "--interval");
        args[intervalIndex + 1] = "0s";

        var exitCode = await ExecuteWithRunner(stressTestRunner, args);

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task Should_BindZeroInterval_When_BatchLoadWithZeroInterval()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var args = CreateArgs(load: "batch", batch: "5", requests: "10");
        var intervalIndex = Array.IndexOf(args, "--interval");
        args[intervalIndex + 1] = "0s";

        await ExecuteWithRunner(stressTestRunner, args);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Interval == TimeSpan.Zero && o.Load == LoadMode.Batch),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("0s")]
    [InlineData("0ms")]
    [InlineData("00:00:00")]
    public void Should_ReturnTrueWhenAllowZero_When_ZeroValues(string value)
    {
        Assert.True(StressTestOptionParser.TryParseInterval(value, allowZero: true, out var interval));
        Assert.Equal(TimeSpan.Zero, interval);
    }

    [Theory]
    [InlineData("0s")]
    [InlineData("0ms")]
    [InlineData("00:00:00")]
    public void Should_ReturnFalseWhenAllowZeroFalse_When_ZeroValues(string value)
    {
        Assert.False(StressTestOptionParser.TryParseInterval(value, allowZero: false, out _));
    }

    private static async Task<int> ExecuteWithRunner(
        IStressTestRunner stressTestRunner,
        string[] args,
        Action<SubstitutedAppDependencies>? configure = null)
    {
        var deps = new SubstitutedAppDependencies(stressTestRunner);
        configure?.Invoke(deps);
        return await new StressorAppRunner(deps.BuildProvider()).RunAsync(args, TestCancellation.Token);
    }

    private static IServiceProvider CreateProvider(IStressTestRunner? stressTestRunner = null) =>
        new SubstitutedAppDependencies(stressTestRunner).BuildProvider();

    [Fact]
    public async Task Should_ReturnExitCodeZero_When_ConfigProvidesRequiredFields()
    {
        const string configPath = "scenario.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var options = CreateOptions() with { Url = "https://example.com/orders" };
        var report = new SessionReport(options, [new RequestOutcome(1, 1, true, false, 200, TimeSpan.Zero, null)], false);
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var exitCode = await ExecuteWithRunner(
            stressTestRunner,
            ["--config", configPath],
            deps => deps.ScenarioReader.ReadAsync(configPath, Arg.Any<CancellationToken>())
                .Returns(new StressTestScenarioDocument
                {
                    Url = "https://example.com/orders",
                    Payload = "payload.json",
                    Requests = 1,
                    Interval = "1s"
                }));

        Assert.Equal(0, exitCode);
        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Url == "https://example.com/orders"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_OverrideConfigCycles_When_CliExplicit()
    {
        const string configPath = "scenario.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(
            stressTestRunner,
            ["--config", configPath, "--cycles", "10"],
            deps => deps.ScenarioReader.ReadAsync(configPath, Arg.Any<CancellationToken>())
                .Returns(new StressTestScenarioDocument
                {
                    Url = "https://example.com",
                    Payload = "payload.json",
                    Requests = 1,
                    Interval = "1s",
                    Cycles = 60
                }));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Cycles == 10),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_NotOverrideConfigCycles_When_CliOmitted()
    {
        const string configPath = "scenario.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(
            stressTestRunner,
            ["--config", configPath],
            deps => deps.ScenarioReader.ReadAsync(configPath, Arg.Any<CancellationToken>())
                .Returns(new StressTestScenarioDocument
                {
                    Url = "https://example.com",
                    Payload = "payload.json",
                    Requests = 1,
                    Interval = "1s",
                    Cycles = 60
                }));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Cycles == 60),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ApplyBetaFlagsFromConfig_When_ConfigProvidesDurationProgressAndDryRun()
    {
        const string configPath = "scenario.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(
            stressTestRunner,
            ["--config", configPath],
            deps => deps.ScenarioReader.ReadAsync(configPath, Arg.Any<CancellationToken>())
                .Returns(new StressTestScenarioDocument
                {
                    Url = "https://example.com",
                    Payload = "payload.json",
                    Requests = 1,
                    Interval = "1s",
                    Duration = "5m",
                    Progress = true,
                    DryRun = true
                }));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o =>
                o.IsDurationLimited
                && o.Duration == TimeSpan.FromMinutes(5)
                && o.Progress
                && o.DryRun),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_ConfigMissingRequiredFields()
    {
        const string configPath = "scenario.json";

        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            ["--config", configPath],
            deps => deps.ScenarioReader.ReadAsync(configPath, Arg.Any<CancellationToken>())
                .Returns(new StressTestScenarioDocument { Url = "https://example.com" }));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_InvalidConfigPath()
    {
        const string path = "missing-scenario.json";

        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            ["--config", path],
            deps => deps.ScenarioReader.ReadAsync(path, Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromException<StressTestScenarioDocument>(new FileNotFoundException())));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_SendCustomHeader_When_HeaderFlagProvided()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(
            stressTestRunner,
            [.. CreateArgs(), "--header", "X-Api-Key: abc123"]);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Headers.ContainsKey("X-Api-Key") && o.Headers["X-Api-Key"] == "abc123"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_MergeHeadersFile_When_HeadersFlagProvided()
    {
        const string headersPath = "headers.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(
            stressTestRunner,
            [.. CreateArgs(), "--headers", headersPath],
            deps => deps.HeadersReader.ReadAsync(headersPath, Arg.Any<CancellationToken>())
                .Returns(new Dictionary<string, string> { ["X-Correlation-Id"] = "run-42" }));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Headers.ContainsKey("X-Correlation-Id") && o.Headers["X-Correlation-Id"] == "run-42"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_InvalidHeaderFormat()
    {
        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            [.. CreateArgs(), "--header", "not-a-header"]);

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_HeadersFileNotFound()
    {
        const string path = "missing-headers.json";

        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            [.. CreateArgs(), "--headers", path],
            deps => deps.HeadersReader.ReadAsync(path, Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromException<IReadOnlyDictionary<string, string>>(new FileNotFoundException())));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_OverrideConfigHeader_When_CliHeaderExplicit()
    {
        const string configPath = "scenario.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(
            stressTestRunner,
            ["--config", configPath, "--header", "X-Api-Key: from-cli"],
            deps => deps.ScenarioReader.ReadAsync(configPath, Arg.Any<CancellationToken>())
                .Returns(new StressTestScenarioDocument
                {
                    Url = "https://example.com",
                    Payload = "payload.json",
                    Requests = 1,
                    Interval = "1s",
                    Headers = new Dictionary<string, string> { ["X-Api-Key"] = "from-config" }
                }));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.Headers.ContainsKey("X-Api-Key") && o.Headers["X-Api-Key"] == "from-cli"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_UseExpectedStatus_When_ExpectStatusFlagProvided()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(
            stressTestRunner,
            [.. CreateArgs(), "--expect-status", "201"]);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.ExpectedStatusCodes.Contains(201)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ParseCommaSeparatedExpectStatus_When_SingleFlag()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(
            stressTestRunner,
            [.. CreateArgs(), "--expect-status", "200,201"]);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.ExpectedStatusCodes.Contains(200) && o.ExpectedStatusCodes.Contains(201)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_InvalidExpectStatus()
    {
        var exitCode = await ExecuteWithRunner(
            Substitute.For<IStressTestRunner>(),
            [.. CreateArgs(), "--expect-status", "not-a-code"]);

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_OverrideConfigExpectStatus_When_CliExplicit()
    {
        const string configPath = "scenario.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        await ExecuteWithRunner(
            stressTestRunner,
            ["--config", configPath, "--expect-status", "201"],
            deps => deps.ScenarioReader.ReadAsync(configPath, Arg.Any<CancellationToken>())
                .Returns(new StressTestScenarioDocument
                {
                    Url = "https://example.com",
                    Payload = "payload.json",
                    Requests = 1,
                    Interval = "1s",
                    ExpectStatus = [200]
                }));

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.ExpectedStatusCodes.SetEquals(new HashSet<int> { 201 })),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_ResponseStatusMismatch()
    {
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var options = CreateOptions() with { ExpectedStatusCodes = new HashSet<int> { 200 } };
        var report = new SessionReport(
            options,
            [new RequestOutcome(1, 1, false, false, 201, TimeSpan.Zero, "HTTP 201 Created — expected 200")],
            false);
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var exitCode = await ExecuteWithRunner(
            stressTestRunner,
            [.. CreateArgs(), "--expect-status", "200"]);

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_WriteReportFile_When_ReportFlagProvided()
    {
        const string reportPath = "report.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var deps = new SubstitutedAppDependencies(stressTestRunner);
        await new StressorAppRunner(deps.BuildProvider()).RunAsync(
            [.. CreateArgs(), "--report", reportPath],
            TestCancellation.Token);

        await deps.ReportWriter.Received(1).WriteAsync(
            Arg.Any<SessionReport>(),
            Arg.Is<string>(path => path == reportPath),
            0,
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_ReturnExitCodeOne_When_ReportWriteFails()
    {
        const string reportPath = "report.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var exitCode = await ExecuteWithRunner(
            stressTestRunner,
            [.. CreateArgs(), "--report", reportPath],
            deps => deps.ReportWriter.WriteAsync(
                    Arg.Any<SessionReport>(),
                    Arg.Any<string>(),
                    Arg.Any<int>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>())
                .Returns<Task>(_ => throw new IOException("write failed")));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Should_OverrideConfigReportPath_When_CliExplicit()
    {
        const string configPath = "scenario.json";
        const string reportPath = "report.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SessionReport(callInfo.ArgAt<StressTestOptions>(0), [], false));

        var deps = new SubstitutedAppDependencies(stressTestRunner);
        deps.ScenarioReader.ReadAsync(configPath, Arg.Any<CancellationToken>())
            .Returns(new StressTestScenarioDocument
            {
                Url = "https://example.com",
                Payload = "payload.json",
                Requests = 1,
                Interval = "1s",
                Report = "./from-config.json"
            });

        await new StressorAppRunner(deps.BuildProvider()).RunAsync(
            ["--config", configPath, "--report", reportPath],
            TestCancellation.Token);

        await stressTestRunner.Received(1).RunAsync(
            Arg.Is<StressTestOptions>(o => o.ReportFilePath == reportPath),
            Arg.Any<CancellationToken>());
        await deps.ReportWriter.Received(1).WriteAsync(
            Arg.Any<SessionReport>(),
            Arg.Is<string>(path => path == reportPath),
            Arg.Any<int>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Should_IncludeExitCodeInReport_When_SessionHasFailures()
    {
        const string reportPath = "report.json";
        var stressTestRunner = Substitute.For<IStressTestRunner>();
        var options = CreateOptions();
        var report = new SessionReport(
            options,
            [new RequestOutcome(1, 1, false, false, 500, TimeSpan.Zero, "error")],
            false);
        stressTestRunner.RunAsync(Arg.Any<StressTestOptions>(), Arg.Any<CancellationToken>()).Returns(report);

        var deps = new SubstitutedAppDependencies(stressTestRunner);
        var exitCode = await new StressorAppRunner(deps.BuildProvider()).RunAsync(
            [.. CreateArgs(), "--report", reportPath],
            TestCancellation.Token);

        Assert.Equal(1, exitCode);
        await deps.ReportWriter.Received(1).WriteAsync(
            Arg.Any<SessionReport>(),
            Arg.Is<string>(path => path == reportPath),
            1,
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    private static string[] CreateArgs(string? method = "POST", string? auth = null, string? verbose = null, string? load = null, string? cycles = null, string? batch = null, string? requests = null, string? duration = null, string? warmup = null, bool progress = false, bool dryRun = false)
    {
        var args = new List<string>
        {
            "--url", "https://example.com",
            "--payload", "payload.json",
            "--requests", requests ?? "1",
            "--interval", "1s"
        };

        if (cycles is not null)
        {
            args.Add("--cycles");
            args.Add(cycles);
        }

        if (method is not null)
        {
            args.Add("--method");
            args.Add(method);
        }

        if (auth is not null)
        {
            args.Add("--auth");
            args.Add(auth);
        }

        if (verbose is not null)
        {
            args.Add("--verbose");
            args.Add(verbose);
        }

        if (load is not null)
        {
            args.Add("--load");
            args.Add(load);
        }

        if (batch is not null)
        {
            args.Add("--batch");
            args.Add(batch);
        }

        if (duration is not null)
        {
            args.Add("--duration");
            args.Add(duration);
        }

        if (warmup is not null)
        {
            args.Add("--warmup");
            args.Add(warmup);
        }

        if (progress)
        {
            args.Add("--progress");
        }

        if (dryRun)
        {
            args.Add("--dry-run");
        }

        return [.. args];
    }

    private static StressTestOptions CreateOptions() =>
        new("https://example.com", "payload.json", HttpMethod.Post, 1, TimeSpan.FromSeconds(1), 1);

}
