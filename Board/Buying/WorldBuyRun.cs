using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Text;
using Dalamud.Plugin.Services;
using ECommons.DalamudServices;
using XivHubPluginKit.Game;
using XivHubPluginKit.Inventory;

namespace XivHubPluginKit.Board.Buying;

/// <summary>What a <see cref="WorldBuyRun"/> reads from the plugin that runs it.</summary>
public interface IWorldBuyRunHost
{
    /// <summary>Prefixes the run's log lines ("Materials").</summary>
    string LogName { get; }

    /// <summary>Prefixes the run's chat lines ("[ffmarket] Materials").</summary>
    string ChatName { get; }

    /// <summary>Where the player answers an ask, for the chat line ("the Craft page").</summary>
    string AskWhere { get; }

    /// <summary>The devlog record kind of a finished run ("materialrun").</summary>
    string RecordKind { get; }

    DevTelemetry? Telemetry { get; }

    /// <summary>Gil every purchase leaves in the bags.</summary>
    long GilReserve { get; }

    /// <summary>Another of the plugin's automations runs, or anything else the run must wait for.</summary>
    bool OtherBusy { get; }

    /// <summary>
    /// Every world's stop from the live shortfall, worlds in <paramref name="visited"/> left out
    /// so a host can move what a visited world couldn't supply onto the worlds still ahead.
    /// Framework thread.
    /// </summary>
    IReadOnlyList<BuyStop> Stops(IReadOnlySet<uint> visited);

    string WorldName(uint worldId);
}

/// <summary>
/// Buys a plugin's board stops world by world: the current world first, then the rest a data
/// center at a time, each through Lifestream's <c>"&lt;World&gt; mb"</c> (a world change through
/// the Ul'dah gateway and a walk to the Sapphire Avenue Exchange board), then home. At each world
/// the stop is rebuilt from the host's live shortfall and bought by the kit's
/// <see cref="BoardBuyer"/>, which asks about a cover past the buy threshold and waits for an
/// answer; each ask is also said in chat, since the plugin's window may be closed while the run
/// travels. An ask left unanswered past <see cref="BoardBuyer.AnswerTimeoutMs"/> stops the run on
/// that world.
///
/// Any failure (a trip that doesn't arrive, a board that doesn't open, a buyer stop) ends the run
/// where it stands and says where; nothing is retried. Framework thread for <see cref="Guard"/>,
/// <see cref="Start"/> and <see cref="Stop"/>; the run itself awaits the framework thread for
/// every game read. Needs <c>KitServices.Init</c> (for <see cref="ItemSheet"/>) and ECommons.
/// </summary>
public sealed class WorldBuyRun(IPluginLog log, IChatGui chat, BoardBuyer buyer, IWorldBuyRunHost host) : IDisposable
{
    /// <summary>How long a trip gets to show Lifestream busy before it is taken to have done nothing.</summary>
    private const long TripStartTimeoutMs = 10_000;
    /// <summary>A world change, including a data center travel queue, and the walk to the board.</summary>
    private const long TripTimeoutMs = 600_000;
    /// <summary>The board's window after Lifestream's last step, its interact, is done.</summary>
    private const long BoardOpenTimeoutMs = 15_000;
    private const int PollMs = 250;

    private CancellationTokenSource? _cts;
    private volatile bool _running;
    private readonly List<string> _report = [];
    private string _status = string.Empty;

    /// <summary>True from <see cref="Start"/> until the run ends.</summary>
    public bool Busy => _running;

    /// <summary>What the run is doing now; empty between runs.</summary>
    public string Status => _status;

    /// <summary>One line per world the current or last run reached, then its skipped lines.</summary>
    public IReadOnlyList<string> Report => _report;

    /// <summary>The last run's outcome; null before any run ends and while one runs.</summary>
    public string? Result { get; private set; }

    /// <summary>Whether the last run reached home with every world bought; false while one runs.</summary>
    public bool Succeeded { get; private set; }

    /// <summary>The worlds this run would visit, in order, from the live shortfall. Framework thread.</summary>
    public IReadOnlyList<BuyStop> Plan() => Order(host.Stops(new HashSet<uint>()).Where(s => !s.Done).ToList());

    /// <summary>
    /// <paramref name="stops"/> in visiting order: the current world first, then its data center's
    /// worlds, then each other data center's together, each group in the host's order. Framework thread.
    /// </summary>
    public IReadOnlyList<BuyStop> Order(IReadOnlyList<BuyStop> stops)
    {
        uint here = Svc.PlayerState.CurrentWorld.RowId;
        uint hereDc = DataCenter(here);
        return stops
            .Select((s, i) => (s, i))
            .OrderBy(t => t.s.WorldId == here ? 0 : 1)
            .ThenBy(t => DataCenter(t.s.WorldId) == hereDc ? 0 : 1)
            .ThenBy(t => DataCenter(t.s.WorldId))
            .ThenBy(t => t.i)
            .Select(t => t.s)
            .ToList();
    }

    /// <summary>Why a run on <paramref name="stops"/> can't start, or null. Framework thread.</summary>
    public string? Guard(IReadOnlyList<BuyStop> stops)
    {
        if (_running || buyer.Busy || host.OtherBusy) return "Another automation is running.";
        if (stops.Count == 0) return "Nothing is left to buy on a board.";
        if (!LifestreamBridge.Installed) return "Install Lifestream to travel between boards.";
        switch (LifestreamBridge.IsBusy())
        {
            case true: return "Lifestream is busy with another trip.";
            case null: return "Lifestream isn't answering yet.";
        }
        if (Svc.Condition[ConditionFlag.BoundByDuty]) return "Leave the duty first.";

        long gil;
        try
        {
            gil = MainBags.ReadGil();
        }
        catch (InvalidOperationException)
        {
            // ClientStructs throws when the inventory manager doesn't resolve after a game update.
            return "Your gil can't be read.";
        }
        long reserve = host.GilReserve;
        long plan = stops.Sum(s => s.GilLeft);
        long spendable = Math.Max(0, gil - reserve);
        if (spendable < plan)
            return $"The plan needs {plan:N0} gil above your {reserve:N0} gil reserve; "
                   + $"you have {spendable:N0}, {plan - spendable:N0} short.";

        int slots = stops.SelectMany(s => s.Open).Where(l => !l.IsCrystal).Sum(l =>
        {
            int stack = Math.Max(1, ItemSheet.StackSize(l.ItemId));
            return (l.Units + stack - 1) / stack;
        });
        int free = MainBags.ReadFreeSlots();
        if (free < slots)
            return $"The buys take up to {slots} bag slots; {free} are free.";
        return null;
    }

    /// <summary>Starts a run over <see cref="Plan"/>. Does nothing while <see cref="Guard"/> gives a reason.</summary>
    public void Start()
    {
        var stops = Plan();
        if (Guard(stops) is not null) return;
        _running = true;
        Succeeded = false;
        Result = null;
        _report.Clear();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var order = stops.Select(s => s.WorldId).ToList();
        uint home = Svc.PlayerState.HomeWorld.RowId;
        _ = Task.Run(() => RunAsync(order, home, _cts.Token));
    }

    /// <summary>Ends the run now: aborts Lifestream's trip and the buyer, and stays where it is.</summary>
    public void Stop()
    {
        if (!_running) return;
        _cts?.Cancel();
        LifestreamBridge.Abort();
        buyer.Stop();
    }

    /// <summary>Framework thread, before the buyer's own dispose.</summary>
    public void Dispose() => Stop();

    private async Task RunAsync(List<uint> order, uint home, CancellationToken ct)
    {
        string? failure = null;
        int units = 0;
        long spent = 0;
        try
        {
            Say($"buying on {order.Count} world(s): {string.Join(", ", order.Select(host.WorldName))}");
            var visited = new HashSet<uint>();
            foreach (uint world in order)
            {
                if (ct.IsCancellationRequested) break;
                string name = host.WorldName(world);
                var stop = await OnFramework(() => StopFor(world, visited));
                if (stop is null)
                {
                    _report.Add($"{name}: nothing left to buy.");
                    visited.Add(world);
                    continue;
                }

                if (await TravelAsync(world, name, ct) is { } trip)
                {
                    failure = trip;
                    break;
                }
                if (ct.IsCancellationRequested) break;

                // The bags can change during the trip; the stop is built again from them.
                stop = await OnFramework(() => StopFor(world, visited));
                if (stop is null)
                {
                    _report.Add($"{name}: nothing left to buy.");
                    visited.Add(world);
                    continue;
                }
                SetStatus($"buying {stop.Open.Count()} line(s) on {name}");
                var started = await OnFramework(() =>
                {
                    if (buyer.Guard(stop) is { } reason) return reason;
                    buyer.Start(stop);
                    return buyer.Busy ? null : "the buyer didn't start.";
                });
                if (started is not null)
                {
                    failure = $"{name}: {started}";
                    break;
                }
                BuyAsk? announced = null;
                await WaitUntilAsync(() =>
                {
                    if (buyer.PendingAsk is { } ask && !ReferenceEquals(ask, announced))
                    {
                        announced = ask;
                        Say($"{ask.Name} is {BuyGuard.OverText(ask.Gil - ask.PlanGil, ask.DiffPercent)} over the plan. "
                            + $"Buy or Skip on {host.AskWhere}; the run stops after {BoardBuyer.AnswerTimeoutMs / 60_000} minutes without an answer.");
                    }
                    return !buyer.Busy;
                }, long.MaxValue, CancellationToken.None);
                visited.Add(world);
                units += buyer.BoughtUnits;
                spent += buyer.Spent;
                _report.Add($"{name}: {buyer.Result}");
                _report.AddRange(buyer.Skipped.Select(s => $"  {s}"));
                log.Information("{Name}: {World}: {Result} ({Skipped} skipped)", host.LogName, name, buyer.Result ?? "",
                    buyer.Skipped.Count);
                foreach (var skip in buyer.Skipped)
                    log.Information("{Name}: {World}: skipped {Skip}", host.LogName, name, skip);
                if (!buyer.Succeeded)
                {
                    failure = $"stopped on {name}.";
                    break;
                }
            }

            if (failure is null && !ct.IsCancellationRequested
                && await OnFramework(() => Svc.PlayerState.CurrentWorld.RowId) != home)
            {
                SetStatus($"going home to {host.WorldName(home)}");
                if (await GoHomeAsync(home, ct) is { } trip)
                    failure = trip;
            }
        }
        catch (Exception ex)
        {
            log.Error(ex, "{Name}: world run failed", host.LogName);
            failure = $"an error ({ex.Message}); see /xllog.";
        }
        finally
        {
            if (ct.IsCancellationRequested && failure is null)
                failure = "stopped by you.";
            Succeeded = failure is null;
            Result = failure is null
                ? $"Bought {units:N0} unit(s) for {spent:N0} gil."
                : $"Stopped after {units:N0} unit(s) for {spent:N0} gil: {failure}";
            Say(Result);
            host.Telemetry?.Record(host.RecordKind, new Dictionary<string, object?>
            {
                ["worlds"] = order.Select(host.WorldName).ToList(),
                ["units"] = units,
                ["spent"] = spent,
                ["failure"] = failure,
                ["report"] = _report.ToList(),
            });
            _status = string.Empty;
            _running = false;
        }
    }

    /// <summary>This world's stop from the live shortfall, past the visited worlds; null when
    /// nothing is left to buy there.</summary>
    private BuyStop? StopFor(uint world, IReadOnlySet<uint> visited)
    {
        var stop = host.Stops(visited).FirstOrDefault(s => s.WorldId == world);
        return stop is { Done: false } ? stop : null;
    }

    /// <summary>
    /// Gets to <paramref name="world"/>'s board with its search window open: nothing to do when it
    /// already is, else Lifestream's <c>"mb"</c> on this world or <c>"&lt;World&gt; mb"</c> on
    /// another. Null on arrival, else what went wrong; a trip still running at the deadline is
    /// aborted.
    /// </summary>
    private async Task<string?> TravelAsync(uint world, string name, CancellationToken ct)
    {
        if (await OnFramework(() => Svc.PlayerState.CurrentWorld.RowId == world && BoardReader.SearchOpen()))
            return null;

        string alias = await OnFramework(() => Svc.PlayerState.CurrentWorld.RowId == world) ? "mb" : $"{name} mb";
        SetStatus($"travelling to {name}'s board");
        if (!await OnFramework(() => LifestreamBridge.RunAlias(alias)))
            return $"Lifestream didn't take \"{alias}\".";
        if (!await WaitUntilAsync(() => LifestreamBridge.IsBusy() == true, TripStartTimeoutMs, ct))
            return ct.IsCancellationRequested ? null : $"Lifestream didn't start \"{alias}\".";
        if (!await WaitUntilAsync(() => LifestreamBridge.IsBusy() == false, TripTimeoutMs, ct))
        {
            await OnFramework(LifestreamBridge.Abort);
            return ct.IsCancellationRequested ? null : $"the trip to {name} was still going after {TripTimeoutMs / 60_000} min; stopped it.";
        }
        if (!await WaitUntilAsync(
                () => Svc.PlayerState.CurrentWorld.RowId == world && BoardReader.SearchOpen(), BoardOpenTimeoutMs, ct))
            return ct.IsCancellationRequested ? null : $"Lifestream finished, but {name}'s market board isn't open.";
        return null;
    }

    private async Task<string?> GoHomeAsync(uint home, CancellationToken ct)
    {
        if (!await OnFramework(() => LifestreamBridge.ChangeWorld(home)))
            return "Lifestream didn't start the trip home.";
        if (!await WaitUntilAsync(() => LifestreamBridge.IsBusy() == true, TripStartTimeoutMs, ct))
            return ct.IsCancellationRequested ? null : "Lifestream didn't start the trip home.";
        if (!await WaitUntilAsync(() => LifestreamBridge.IsBusy() == false, TripTimeoutMs, ct))
        {
            await OnFramework(LifestreamBridge.Abort);
            return ct.IsCancellationRequested ? null : "the trip home was still going; stopped it.";
        }
        return null;
    }

    private static uint DataCenter(uint world) =>
        KitServices.DataManager.GetExcelSheet<Lumina.Excel.Sheets.World>().GetRowOrDefault(world)?.DataCenter.RowId ?? 0;

    private static Task<T> OnFramework<T>(Func<T> f) => Svc.Framework.RunOnFrameworkThread(f);

    private static Task OnFramework(Action a) => Svc.Framework.RunOnFrameworkThread(a);

    private static async Task<bool> WaitUntilAsync(Func<bool> condition, long timeoutMs, CancellationToken ct)
    {
        long deadline = timeoutMs == long.MaxValue ? long.MaxValue : Environment.TickCount64 + timeoutMs;
        while (!ct.IsCancellationRequested)
        {
            if (await Svc.Framework.RunOnFrameworkThread(condition))
                return true;
            if (Environment.TickCount64 > deadline)
                return false;
            await Task.Delay(PollMs, CancellationToken.None);
        }
        return false;
    }

    private void SetStatus(string status)
    {
        _status = status;
        log.Information("{Name}: {Status}", host.LogName, status);
    }

    /// <summary>An echo line, so an unattended run's account reaches chat.</summary>
    private void Say(string line)
    {
        log.Information("{Name}: {Line}", host.LogName, line);
        chat.Print(new XivChatEntry { Type = XivChatType.Echo, Message = $"{host.ChatName}: {line}" });
    }
}
