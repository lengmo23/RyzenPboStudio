using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using RyzenPboStudio;

int passed = 0, failed = 0;
void Check(string name, bool ok, string? detail = null)
{
    if (ok) passed++; else failed++;
    if (!ok) Console.WriteLine($"FAIL {name}{(detail == null ? "" : ": " + detail)}");
}
void Throws(string name, string code, Action action)
{
    try { action(); Check(name, false, "no error"); }
    catch (AiException e) { Check(name, e.Code == code, $"{e.Code}: {e.Message}"); }
}
static T P<T>(string json) where T : class => AiProtocol.Parse<T>(JsonDocument.Parse(json).RootElement.Clone());

// CO
int?[] co = { -10, -20, null, 5 };
bool[] off = { false, false, true, false };
List<int> Co(string json, int?[]? now = null, int min = -50) => AiGuard.PlanCo(P<CoParams>(json), now ?? co, off, min, 30);
Check("co partial", Co("""{"cores":[{"core":0,"co":-15}]}""").SequenceEqual(new[] { -15, -20, 0, 5 }));
Check("co raise is free", Co("""{"cores":[{"core":1,"co":30}]}""")[1] == 30);
Throws("co step", "step_too_large", () => Co("""{"cores":[{"core":0,"co":-16}]}"""));
Throws("co max", "out_of_range", () => Co("""{"cores":[{"core":0,"co":31}]}"""));
Throws("co zen3 min", "out_of_range", () => Co("""{"cores":[{"core":0,"co":-31}]}""", new int?[] { -30, 0, null, 0 }, -30));
Throws("co disabled", "invalid_params", () => Co("""{"cores":[{"core":2,"co":0}]}"""));
Throws("co twice", "invalid_params", () => Co("""{"cores":[{"core":0,"co":-11},{"core":0,"co":-12}]}"""));
Throws("co no such core", "invalid_params", () => Co("""{"cores":[{"core":4,"co":0}]}"""));
Throws("co negative core", "invalid_params", () => Co("""{"cores":[{"core":-1,"co":0}]}"""));
Throws("co missing value", "invalid_params", () => Co("""{"cores":[{"core":0}]}"""));
Throws("co null entry", "invalid_params", () => Co("""{"cores":[null]}"""));
Throws("co empty", "invalid_params", () => Co("{}"));
Throws("co unread", "read_failed", () => Co("""{"cores":[{"core":0,"co":-11}]}""", new int?[] { -10, null, null, 5 }));
Throws("co misspelled", "invalid_params", () => Co("""{"cores":[{"core":0,"offset":-11}]}"""));
Throws("co fraction", "invalid_params", () => Co("""{"cores":[{"core":0,"co":-10.5}]}"""));

// UI names for AI
L.Init(L.English);
Check("labels english", L.Code == "en" && L.FilePath == null && AiUiLabels.Current().Count == 0);
L.Init("no-such");
Check("labels missing file", L.Code == "en" && L.FilePath == null && AiUiLabels.Current().Count == 0);
foreach (var (code, _) in L.Available().Where(l => l.Code != L.English))
{
    L.Init(code);
    var lines = File.ReadAllLines(L.FilePath!);
    var names = AiUiLabels.Current();
    Check($"result labels {code}", new[] { "Core stats", "Core errors", "Group steps", "CO history", "Chart", "Comparison", "Result table" }
        .All(key => names.TryGetValue(key, out var name) && !string.IsNullOrWhiteSpace(name)));
    Check($"labels {code}", names.Count == 22 && names.All(n => lines.Contains($"{n.Key}={n.Value}")), string.Join(", ", names.Where(n => !lines.Contains($"{n.Key}={n.Value}")).Select(n => n.Key)));
}
L.Init("zh-Hans");
Check("labels value", AiUiLabels.Current()["Let AI handle it"] == "交给 AI" && Path.IsPathFullyQualified(L.FilePath!));
L.Init(L.English);

// PBO
var now = new PboValues(5700, 200, 225, 160, 1);
PboValues Pbo(string json, PboValues? cur = null, PboValues? ceil = null) => AiGuard.PlanPbo(P<PboValues>(json), cur ?? now, ceil ?? now, 4300);
Check("pbo only changes", Pbo("""{"ppt":180,"edc":225}""") == new PboValues(null, 180, null, null, null));
Check("pbo back up to ceiling", Pbo("""{"ppt":200}""", now with { Ppt = 150 }).Ppt == 200);
Throws("pbo above ceiling", "above_ceiling", () => Pbo("""{"ppt":201}"""));
Throws("pbo scalar above ceiling", "above_ceiling", () => Pbo("""{"scalar":2}"""));
Throws("pbo raised by user after grant", "above_ceiling", () => Pbo("""{"ppt":240}""", now with { Ppt = 250 }));
Throws("pbo fmax step", "out_of_range", () => Pbo("""{"fmax":5690}"""));
Throws("pbo fmax below base", "out_of_range", () => Pbo("""{"fmax":4200}"""));
Throws("pbo ppt low", "out_of_range", () => Pbo("""{"ppt":29}"""));
Throws("pbo zen3 fmax", "unsupported", () => Pbo("""{"fmax":4500}""", now with { Fmax = null }));
Throws("pbo transient read", "read_failed", () => AiGuard.PlanPbo(new(null, 162, null, null, null),
    now with { Ppt = null }, now, 4300, new Dictionary<string, string> { ["ppt"] = "layout_unknown" }));
Throws("pbo no ceiling", "above_ceiling", () => Pbo("""{"ppt":100}""", null, now with { Ppt = null }));
var locked = new PboValues(5450, 88, 150, 75, 1);
Check("pbo ceiling one ccd", AiGuard.PboCeiling(locked, false, 1) == new PboValues(5450, 162, 180, 120, 1));
Check("pbo ceiling two ccds", AiGuard.PboCeiling(locked, false, 2) == new PboValues(5450, 270, 255, 210, 1));
Check("pbo ceiling keeps higher", AiGuard.PboCeiling(now, false, 1) == now);
Check("pbo ceiling laptop", AiGuard.PboCeiling(locked, true, 2) == locked);
Check("pbo ceiling unsupported", AiGuard.PboCeiling(locked with { Fmax = null, Ppt = null }, false, 1) is { Fmax: null, Ppt: null });
Check("pbo raise from 88 W", Pbo("""{"ppt":162,"tdc":120,"edc":180}""", locked, AiGuard.PboCeiling(locked, false, 1)) == new PboValues(null, 162, 180, 120, null));
Throws("pbo raise too far", "above_ceiling", () => Pbo("""{"ppt":163}""", locked, AiGuard.PboCeiling(locked, false, 1)));
Throws("pbo empty", "invalid_params", () => Pbo("{}"));

// Curve Shaper
var grid = new int[5, 3];
grid[4, 2] = -10;
int[,] Cs(string json) => AiGuard.PlanCs(P<CsParams>(json), grid);
var cs = Cs("""{"cells":[{"band":"max","temp":"high","value":-15}]}""");
Check("cs partial", cs[4, 2] == -15 && cs.Cast<int>().Count(v => v != 0) == 1 && grid[4, 2] == -10);
Throws("cs step", "step_too_large", () => Cs("""{"cells":[{"band":"min","temp":"low","value":-6}]}"""));
Throws("cs range", "out_of_range", () => Cs("""{"cells":[{"band":"min","temp":"low","value":31}]}"""));
Throws("cs band", "invalid_params", () => Cs("""{"cells":[{"band":"top","temp":"low","value":0}]}"""));
Throws("cs null", "invalid_params", () => Cs("""{"cells":[null]}"""));

// Voltage alignment and CCD limit
int Align(string json, int min = -50) => AiGuard.PlanAlign(P<AlignParams>(json), min, 30);
Check("align start", Align("""{"start_co":-20}""") == -20 && Align("""{"start_co":0}""") == 0 && Align("""{"start_co":-30}""") == -30);
Throws("align too deep", "out_of_range", () => Align("""{"start_co":-31}"""));
Throws("align too high", "out_of_range", () => Align("""{"start_co":31}"""));
Throws("align missing", "invalid_params", () => Align("{}"));
(int, int) Limit(string json, int ccds = 2) => AiGuard.PlanLimit(P<LimitParams>(json), ccds);
Check("limit", Limit("""{"ccd":1,"mhz":4500}""") == (1, 4500) && Limit("""{"ccd":0,"mhz":0}""") == (0, 0));
Throws("limit low", "out_of_range", () => Limit("""{"ccd":1,"mhz":2999}"""));
Throws("limit negative", "out_of_range", () => Limit("""{"ccd":1,"mhz":-1}"""));
Throws("limit no such ccd", "invalid_params", () => Limit("""{"ccd":1,"mhz":4500}""", 1));
Throws("limit missing mhz", "invalid_params", () => Limit("""{"ccd":1}"""));
// 2 CCDs with 4 cores each, core 6 disabled.
var limitOff = Enumerable.Range(0, 8).Select(i => i == 6).ToList();
HashSet<int>? LimitCores(string json) => AiGuard.PlanLimitCores(P<LimitParams>(json), 4, limitOff);
Check("limit whole ccd", LimitCores("""{"ccd":1,"mhz":4500}""") == null);
Check("limit single cores", LimitCores("""{"ccd":1,"mhz":4500,"cores":[4,7]}""") is { Count: 2 } lc && lc.Contains(4) && lc.Contains(7));
Check("limit every enabled core is the ccd", LimitCores("""{"ccd":1,"mhz":4500,"cores":[4,5,7]}""") == null);
Throws("limit core on other ccd", "invalid_params", () => LimitCores("""{"ccd":1,"mhz":4500,"cores":[3]}"""));
Throws("limit disabled core", "invalid_params", () => LimitCores("""{"ccd":1,"mhz":4500,"cores":[6]}"""));
Throws("limit no such core", "invalid_params", () => LimitCores("""{"ccd":1,"mhz":4500,"cores":[8]}"""));
Throws("limit repeated core", "invalid_params", () => LimitCores("""{"ccd":1,"mhz":4500,"cores":[4,4]}"""));
Throws("limit empty cores", "invalid_params", () => LimitCores("""{"ccd":1,"mhz":4500,"cores":[]}"""));
Throws("limit undo single core", "invalid_params", () => LimitCores("""{"ccd":1,"mhz":0,"cores":[4]}"""));
void Options(string json) => AiGuard.CheckOptions(P<OptionParams>(json), 5);
Options("""{"co_backoff_step":5}""");
Options("""{"close_to_tray":false}""");
Throws("options empty", "invalid_params", () => Options("{}"));
Throws("options step low", "out_of_range", () => Options("""{"co_backoff_step":0}"""));
Throws("options step high", "out_of_range", () => Options("""{"co_backoff_step":6}"""));
Throws("options no expert mode", "invalid_params", () => Options("""{"expert_mode":true}"""));

// Memory
void Mem(string json) => AiGuard.CheckMemory(P<MemFillParams>(json));
void Ok(string name, Action action)
{
    try { action(); Check(name, true); }
    catch (AiException e) { Check(name, false, $"{e.Code}: {e.Message}"); }
}
Ok("memory profile", () => Mem("""{"profile":1}"""));
Ok("memory preset and values", () => Mem("""{"preset":"a/b","values":[{"function":"Set Tcl","value":"30"},{"function":"Set VDDIO","value":"1.43"}]}"""));
Ok("memory voltage in mV", () => Mem("""{"values":[{"function":"Set DIMM VDDQ","value":"1430"}]}"""));
Throws("memory empty", "invalid_params", () => Mem("{}"));
Throws("memory no values", "invalid_params", () => Mem("""{"values":[]}"""));
Throws("memory both sources", "invalid_params", () => Mem("""{"profile":1,"preset":"a"}"""));
Throws("memory twice", "invalid_params", () => Mem("""{"values":[{"function":"Set Tcl","value":"30"},{"function":"set tcl","value":"28"}]}"""));
Throws("memory missing value", "invalid_params", () => Mem("""{"values":[{"function":"Set Tcl"}]}"""));
Throws("memory own voltage", "out_of_range", () => Mem("""{"values":[{"function":"Set VDDIO","value":"1.44"}]}"""));
Throws("memory own voltage mV", "out_of_range", () => Mem("""{"preset":"a","values":[{"function":"set dimm vddq","value":"1500"}]}"""));
Throws("memory voltage text", "out_of_range", () => Mem("""{"values":[{"function":"Set VDDIO","value":"high"}]}"""));
Ok("memory config file", () => Mem("""{"config":"{}","values":[{"function":"Set Tcl","value":"30"}]}"""));
Throws("memory config and preset", "invalid_params", () => Mem("""{"config":"{}","preset":"a"}"""));
Ok("voltage at standard", () => AiGuard.CheckDramVoltage(1430, false, true, false));
Ok("voltage unlocked", () => AiGuard.CheckDramVoltage(1500, true, false, false));
Ok("voltage accepted", () => AiGuard.CheckDramVoltage(1500, false, false, true));
Throws("voltage limited", "voltage_unconfirmed", () => AiGuard.CheckDramVoltage(1440, false, false, false));
Throws("voltage from file", "voltage_unconfirmed", () => AiGuard.CheckDramVoltage(1440, true, true, false));
Ok("voltage from file accepted", () => AiGuard.CheckDramVoltage(1440, true, true, true));

// Profiles
Check("profile parts", AiGuard.PlanProfile(P<ProfileParams>("""{"co":true,"cs":false}""")) == (true, false, false));
Throws("profile nothing chosen", "invalid_params", () => AiGuard.PlanProfile(P<ProfileParams>("""{"co":false}""")));
Throws("startup misspelled", "invalid_params", () => P<StartupParams>("""{"apply_co":true}"""));

Ok("laptop CPU VDDIO", () => AiGuard.CheckCpuVddio(1200, true));
Throws("laptop CPU VDDIO high", "out_of_range", () => AiGuard.CheckCpuVddio(1210, true));
Ok("desktop CPU VDDIO", () => AiGuard.CheckCpuVddio(1500, false));
Throws("desktop CPU VDDIO high", "out_of_range", () => AiGuard.CheckCpuVddio(1510, false));

// Tests
string[] known = { "BKT", "BBP", "SFTv4", "SNT", "SVT", "FFTv4", "N63", "VT3" };
AiTestPlan Test(string json, int ccds = 2) => AiGuard.PlanTest(P<TestParams>(json), known, "YC018", off, ccds, 120, 3);
var single = Test("""{"mode":"vt3"}""");
Check("test defaults", single is { Mode: "VT3", Seconds: 120, Rounds: 3, Scope: "ALL", AutoAdjust: true, Steps: null });
Check("test ccd", Test("""{"mode":"VT3","scope":"ccd","ccd":1}""") is { Scope: "CCD", Ccd: 1 });
Check("test custom", Test("""{"mode":"VT3","scope":"custom","cores":[3,0]}""").Cores.SequenceEqual(new[] { 0, 3 }));
Check("test seq", Test("""{"mode":"SEQ","steps":[{"test":"BKT","rounds":2,"seconds":60},{"test":"vt3"}]}""").Steps!.SequenceEqual(new[] { ("BKT", 2, 60), ("VT3", 3, 120) }));
Check("test saved combo", Test("""{"mode":"COMBO"}""") is { ComboTests: null, ComboRounds: null, ComboSeconds: null });
Check("test combo", Test("""{"mode":"COMBO","tests":["BKT","N63"],"seconds":90}""") is { ComboRounds: 3, ComboSeconds: 90 });
foreach (var (name, json) in new[]
{
    ("mode missing", "{}"), ("mode unknown", """{"mode":"ABC"}"""), ("steps on single", """{"mode":"VT3","steps":[]}"""),
    ("one step", """{"mode":"SEQ","steps":[{"test":"BKT"}]}"""), ("step repeats", """{"mode":"SEQ","steps":[{"test":"BKT"},{"test":"BKT"}]}"""),
    ("null step", """{"mode":"SEQ","steps":[null,null]}"""), ("one combo", """{"mode":"COMBO","tests":["BKT"]}"""),
    ("ccd range", """{"mode":"VT3","scope":"ccd","ccd":2}"""), ("ccd missing", """{"mode":"VT3","scope":"ccd"}"""),
    ("cores without custom", """{"mode":"VT3","cores":[0]}"""), ("custom disabled core", """{"mode":"VT3","scope":"custom","cores":[2]}"""),
    ("scope unknown", """{"mode":"VT3","scope":"half"}"""), ("bench scope", """{"mode":"YC018","scope":"each_ccd"}"""),
})
    Throws("test " + name, "invalid_params", () => Test(json));
Throws("test one ccd", "invalid_params", () => Test("""{"mode":"VT3","scope":"each_ccd"}""", 1));
Throws("test seconds", "out_of_range", () => Test("""{"mode":"VT3","seconds":3601}"""));
Throws("test rounds", "out_of_range", () => Test("""{"mode":"VT3","rounds":0}"""));

// Log buffer
var log = new AiLogBuffer();
for (int i = 1; i <= AiLogBuffer.Capacity + 10; i++) log.Add("line " + i);
JsonElement Read(long? after, int? limit) => JsonSerializer.SerializeToElement(log.Read(after, limit), AiProtocol.Json);
Check("log latest", Read(null, 2).GetProperty("lines")[1].GetProperty("seq").GetInt64() == AiLogBuffer.Capacity + 10);
Check("log missed", Read(0, 5) is var r && r.GetProperty("missed").GetInt64() == 10 && r.GetProperty("next_after").GetInt64() == 15);
Check("log nothing new", Read(AiLogBuffer.Capacity + 10, 5) is var e0 && e0.GetProperty("lines").GetArrayLength() == 0 && e0.GetProperty("next_after").GetInt64() == AiLogBuffer.Capacity + 10);

// Reports
var report = new TestReport("ai");
report.AddEvent("core_error", "BKT", [3], [1], [0, -20], [0, -18]);
report.Fail(TestOutcome.CoLimit);
report.Fail(TestOutcome.WriteFailed);
report.Finish(null);
var data = report.Snapshot();
Check("report keeps first failure", data.Outcome == TestOutcome.CoLimit && data.Events[0].CoChanges.Single() == new CoChange(1, -20, -18));
Check("report without reason", new TestReport("ai") is var bare && Finish(bare) == TestOutcome.Error);
static TestOutcome Finish(TestReport t) { t.Finish(null); return t.Snapshot().Outcome; }

// Test statistics
var t0 = new DateTime(2026, 1, 1);
MonitorSnapshot Sample(double second, double load, double temp, double f0 = 5400, double f1 = 5300, bool htf = false, double? cap = 5450) => new(
    t0.AddSeconds(second), [new(0, 0, f0, f0, 1.2, load), new(1, 0, f1, f1, 1.2, load), new(8, 1, 4000, 100, 1.0, 1)], [temp], temp, 95,
    temp * 2, 162, 100, 120, 150, 180, 1.2, 1.2, 5450, 5450, htf, cap, 105, 2000, 3000);
var st = new TestReport("ai");
st.AddSample(Sample(0, 100, 99));
Check("stats none before a test", st.Snapshot().Stats.Count == 0);
st.BeginStats("BKT", [0, 1]);
st.AddSample(Sample(0, 5, 40));                       // y-cruncher still starting
st.AddSample(Sample(10, 100, 60));                    // load starts
st.AddSample(Sample(29, 100, 99));                    // still warming up
Check("stats none while warming up", st.Snapshot().Stats.Count == 0);
st.AddSample(Sample(30, 100, 80));
st.AddSample(Sample(31, 100, 84, 5500, 5200, true));
st.AddSample(Sample(32, 3, 50));                      // gap between tests
var bkt = st.Snapshot().Stats.Single();
Check("stats averages", bkt is { Test: "BKT", Samples: 2, Seconds: 1, AvgTempC: 82, MaxTempC: 84, AvgPptW: 164, MaxPptW: 168, PptLimitW: 162, HtfLimitedPercent: 50 });
Check("stats core clocks", bkt.CoreFreq.SequenceEqual([new CoreFreq(0, 5450), new CoreFreq(1, 5250)]) && bkt.TargetMhz == 5722);
st.BeginStats("SVT", [0, 1]);
st.AddSample(Sample(100, 100, 70));
st.AddSample(Sample(120, 100, 70, cap: null));
Check("stats per test", st.Snapshot().Stats is [{ Test: "BKT", Samples: 2 }, { Test: "SVT", Samples: 1, HtfLimitedPercent: null }]);
st.BeginStats("BKT", [0, 1]);
st.AddSample(Sample(200, 100, 75));
st.AddSample(Sample(220, 100, 75));
Check("stats of the last run", st.Snapshot().Stats is [{ Test: "SVT" }, { Test: "BKT", Samples: 1, MaxTempC: 75 }]);
st.BeginStats("BKT", [8]);
Check("stats per scope", st.Snapshot().Stats.Count == 2);
st.Finish(TestOutcome.Passed);
st.AddSample(Sample(300, 100, 90));
st.AddSample(Sample(330, 100, 90));
Check("stats closed after the test", st.Snapshot().Stats.Count == 2);
Check("stats names", JsonSerializer.Serialize(bkt, AiProtocol.Json) is var sj && sj.Contains("\"core_freq\":[{\"core\":0,\"avg_mhz\":5450}") && sj.Contains("\"htf_limited_percent\":50"));

var originalEdc = JsonSerializer.SerializeToElement(Sample(0, 100, 72), AiProtocol.Json);
Check("raw EDC on CPUs without estimation", originalEdc.GetProperty("edc_a").GetDouble() == 150
    && originalEdc.GetProperty("edc_raw_a").GetDouble() == 150 && !originalEdc.GetProperty("edc_estimated").GetBoolean()
    && bkt is { MaxEdcA: 150, MaxEdcRawA: 150, MaxEdcEstimated: false, EdcLimitA: 180 });
var estimated = Sample(20, 100, 70) with { EdcRawA = 135, EdcEstimateA = 108.4 };
var liveEdc = JsonSerializer.SerializeToElement(estimated, AiProtocol.Json);
Check("Vermeer estimates are numeric and labeled", liveEdc.GetProperty("edc_a").GetDouble() == 108.4
    && liveEdc.GetProperty("edc_raw_a").GetDouble() == 135 && liveEdc.GetProperty("edc_estimated").GetBoolean()
    && liveEdc.GetProperty("edc_limit_a").GetDouble() == 180 && !liveEdc.TryGetProperty("edc_estimate_a", out _));
var mixed = new TestReport("ai");
mixed.BeginStats("BKT", [0, 1]);
mixed.AddSample(Sample(0, 100, 70) with { EdcRawA = 179, EdcEstimateA = 170 });
mixed.AddSample(estimated);
mixed.AddSample(Sample(21, 100, 70) with { EdcRawA = 157, EdcEstimateA = 101 });
mixed.AddSample(Sample(22, 100, 70) with { EdcRawA = 159 });
mixed.AddSample(Sample(23, 100, 70) with { EdcRawA = null });
var edcStage = JsonSerializer.SerializeToElement(mixed.Snapshot(), AiProtocol.Json).GetProperty("stats")[0];
Check("peak estimates exclude warmup and raw fallback, preserve independent raw maximum",
    edcStage.GetProperty("max_edc_a").GetDouble() == 108.4 && edcStage.GetProperty("max_edc_raw_a").GetDouble() == 159
    && edcStage.GetProperty("max_edc_estimated").GetBoolean() && edcStage.GetProperty("edc_limit_a").GetDouble() == 180);
mixed.BeginStats("BKT", [0, 1]);
mixed.AddSample(Sample(30, 100, 70));
mixed.AddSample(Sample(50, 100, 70) with { EdcRawA = null });
Check("EDC unavailable after a restart", mixed.Snapshot().Stats.Single() is
    { MaxEdcA: null, MaxEdcRawA: null, MaxEdcEstimated: false });
mixed.AddSample(Sample(51, 100, 70) with { EdcEstimateA = 150 });
Check("equal values still identify an estimate", mixed.Snapshot().Stats.Single() is
    { MaxEdcA: 150, MaxEdcRawA: 150, MaxEdcEstimated: true });

var align = new MeasureReport("ai", "align");
align.AddRow(new ScbRow(0, 0, 5500, 1.2));
align.SetCo([-20, -25]);
align.Finish(MeasureOutcome.Done);
Check("alignment report", align.Id.StartsWith("align-") && align.Snapshot() is { Outcome: MeasureOutcome.Done, Rows.Count: 1, Co: [-20, -25] });

// Reference core 0 on CCD0; CCD1 has none. 0.5 mV per MHz.
var alignRef = new AlignRef(new Dictionary<int, int> { [0] = 0 }, 0.0005, new HashSet<int> { 3 }, new HashSet<int> { 4 });
ScbRow[] judged =
[
    new(0, 0, 5500, 1.200), new(1, 0, 5520, 1.212), new(2, 0, 5500, 1.188), new(3, 0, 5500, 1.188), new(4, 0, 5500, 1.215),
    new(5, 0, 5500, 1.212), new(6, 0, 5500, 1.2, Errors: 1), new(7, 0, 5500, 1.2, Valid: false), new(8, 1, 5500, 1.2),
];
Check("align states", judged.Select(r => alignRef.Judge(r, judged).State)
    .SequenceEqual(["reference", "aligned", "low", "low_ok", "error_limit", "high", "error", "invalid", null]));
Check("align delta", alignRef.Judge(judged[5], judged).DeltaMv == 12 && alignRef.Judge(judged[1], judged).DeltaMv == 2);
Check("align without reference row", alignRef.Judge(judged[1], [judged[1]]).State == "invalid");
var edge = judged[1] with { Freq = 5500, AlignV = 1.205 };
Check("align inclusive boundary", alignRef.Judge(edge, judged).State == "aligned" &&
    alignRef.Judge(edge with { AlignV = 1.19496 }, judged) is ("low", < -5));
Check("align stopped even inside band", alignRef.Judge(judged[4] with { AlignV = 1.202 }, judged).State == "error_limit");
Check("align never uses an errored or foreign reference",
    alignRef.Judge(edge, [judged[0] with { Errors = 1 }]).State == "invalid" &&
    alignRef.Judge(edge, [judged[0] with { Ccd = 1 }]).State == "invalid");

// Pipe
string pipe = "RyzenPboStudio.Test." + Environment.ProcessId;
var host = new FakeHost();
// The default rights let only an elevated process open further instances, and this test usually is not elevated.
var full = new PipeSecurity();
full.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
var server = new AiPipeServer(host, pipe, full);
server.Start();

const string Hello = """{"id":1,"method":"hello","params":{"protocol":1,"client":"test\u0007"}}""";
using (var c = await Client.OpenAsync(pipe))
{
    var hello = await c.CallAsync(Hello);
    Check("hello", hello.GetProperty("ok").GetBoolean() && hello.GetProperty("id").GetInt32() == 1);
    await Until(() => host.Count == 1);
    Check("client counted, name cleaned", host.Count == 1 && host.LastClient == "test");
    Check("read allowed", (await c.CallAsync("""{"id":"a","method":"get_status"}""")).GetProperty("result").GetProperty("method").GetString() == "get_status");
    host.AiEnabled = false;
    Check("read refused when off", Code(await c.CallAsync("""{"id":2,"method":"get_status"}""")) == "not_allowed");
    Check("write refused when off", Code(await c.CallAsync("""{"id":3,"method":"set_startup","params":{"apply_pbo":true}}""")) == "not_allowed");
    host.AiEnabled = true;
    foreach (string method in new[] { "start_test", "start_htfmax", "limit_ccd", "save_profile", "load_profile", "set_startup", "export", "fill_memory" })
        Check(method + " reaches the program", (await c.CallAsync($$"""{"id":4,"method":"{{method}}"}""")).GetProperty("result").GetProperty("method").GetString() == method);
    Check("unknown method", Code(await c.CallAsync("""{"id":5,"method":"write_bios"}""")) == "unknown_method");
    Check("bad json keeps connection", Code(await c.CallAsync("{nope")) == "invalid_request");
    Check("array request", Code(await c.CallAsync("[]")) == "invalid_request");
    Check("host error", Code(await c.CallAsync("""{"id":6,"method":"apply_pbo"}""")) == "internal_error");
    Check("host refusal", Code(await c.CallAsync("""{"id":7,"method":"apply_cs"}""")) == "busy");
    Check("still usable", (await c.CallAsync("""{"id":8,"method":"get_log"}""")).GetProperty("id").GetInt32() == 8);
}
await Until(() => host.Count == 0);
Check("disconnect counted", host.Count == 0);

using (var c = await Client.OpenAsync(pipe))
    Check("hello required", Code(await c.CallAsync("""{"id":1,"method":"get_status"}""")) == "hello_required" && await c.ClosedAsync());
using (var c = await Client.OpenAsync(pipe))
    Check("protocol mismatch", Code(await c.CallAsync("""{"id":1,"method":"hello","params":{"protocol":2}}""")) == "protocol_mismatch" && await c.ClosedAsync());
using (var c = await Client.OpenAsync(pipe))
{
    await c.CallAsync(Hello);
    try { await c.SendAsync(new string('x', AiProtocol.MaxRequestBytes + 10)); } catch (IOException) { }
    Check("oversized request closes", await c.ClosedAsync());
}

// Every slot is reusable after abrupt disconnects.
for (int i = 0; i < 12; i++) (await Client.OpenAsync(pipe)).Dispose();
var many = new List<Client>();
for (int i = 0; i < 4; i++)
{
    many.Add(await Client.OpenAsync(pipe));
    Check($"client {i}", (await many[i].CallAsync(Hello)).GetProperty("ok").GetBoolean());
}
bool fifth;
try { (await Client.OpenAsync(pipe, 300)).Dispose(); fifth = true; } catch (TimeoutException) { fifth = false; }
Check("fifth client waits", !fifth);

// A request in flight when the server stops does not cancel the host's work.
var slow = many[0].CallAsync("""{"id":9,"method":"apply_co"}""");
await Until(() => host.SlowStarted);
server.Dispose();
bool dropped;
try { await slow; dropped = false; } catch (IOException) { dropped = true; }
host.Release.SetResult();
await Until(() => host.SlowFinished);
Check("stop drops reply, work finishes", dropped && host.SlowFinished);
foreach (var c in many) c.Dispose();
await Until(() => host.Count == 0);

// Restart, and a name that is already taken.
server = new AiPipeServer(host, pipe, full);
server.Start();
using (var c = await Client.OpenAsync(pipe)) Check("restart", (await c.CallAsync(Hello)).GetProperty("ok").GetBoolean());
host.Errors = 0;
var second = new AiPipeServer(host, pipe, full);
second.Start();
await Until(() => host.Errors > 0);
Check("name taken is reported", host.Errors == 1);
server.Dispose();

// Default rights: a non-elevated client connects but cannot create an instance of the pipe.
using (var guarded = new AiPipeServer(host, pipe + ".guarded"))
{
    guarded.Start();
    using var c = await Client.OpenAsync(pipe + ".guarded");
    Check("default rights: client", (await c.CallAsync(Hello)).GetProperty("ok").GetBoolean());
    if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
    {
        bool refused;
        try { new NamedPipeServerStream(pipe + ".guarded", PipeDirection.InOut, 4).Dispose(); refused = false; }
        catch (UnauthorizedAccessException) { refused = true; }
        Check("default rights: no impostor", refused);
    }
}

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

static string? Code(JsonElement reply) => reply.TryGetProperty("error", out var e) ? e.GetProperty("code").GetString() : null;
static async Task Until(Func<bool> done)
{
    for (int i = 0; i < 300 && !done(); i++) await Task.Delay(10);
}

/// <summary>Stands in for the row type in SingleCoreBoost.cs, which needs the hardware layer.</summary>
internal sealed record ScbRow(int Slot, int Ccd, double Freq, double AlignV, long Errors = 0, bool Valid = true);

internal sealed class FakeHost : IAiHost
{
    public volatile bool SlowStarted, SlowFinished;
    public volatile int Count, Errors;
    public string LastClient = "";
    public readonly TaskCompletionSource Release = new();
    public bool AiEnabled { get; set; } = true;
    public string AiAppVersion => "V0.0.0";

    public async Task<object> RunAiMethodAsync(string method, JsonElement? args)
    {
        if (method == "apply_pbo") throw new InvalidOperationException("boom");
        if (method == "apply_cs") throw new AiException("busy", "busy");
        if (method == "apply_co")
        {
            SlowStarted = true;
            await Release.Task;
            SlowFinished = true;
        }
        return new { method };
    }

    public void OnAiClientsChanged(int count, string client, bool connected) => (Count, LastClient) = (count, client);
    public void OnAiError(string message) => Errors++;
}

internal sealed class Client : IDisposable
{
    private readonly NamedPipeClientStream _pipe;
    private readonly StreamReader _reader;

    private Client(NamedPipeClientStream pipe) => (_pipe, _reader) = (pipe, new StreamReader(pipe, new UTF8Encoding(false)));

    public static async Task<Client> OpenAsync(string name, int timeout = 5000)
    {
        var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        try { await pipe.ConnectAsync(timeout); }
        catch { pipe.Dispose(); throw; }
        return new Client(pipe);
    }

    public Task SendAsync(string line) => _pipe.WriteAsync(Encoding.UTF8.GetBytes(line + "\n")).AsTask();

    public async Task<JsonElement> CallAsync(string line)
    {
        await SendAsync(line);
        string reply = await _reader.ReadLineAsync() ?? throw new IOException("closed");
        return JsonDocument.Parse(reply).RootElement.Clone();
    }

    public async Task<bool> ClosedAsync()
    {
        try { return await _reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(3)) == null; }
        catch (IOException) { return true; }
    }

    public void Dispose() => _pipe.Dispose();
}
