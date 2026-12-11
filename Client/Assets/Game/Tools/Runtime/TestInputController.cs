#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>F10으로 반복 가능한 이동·점프 입력을 재생하는 개발용 도구입니다.</summary>
internal sealed class TestInputController
{
    private const int PatternTickRate = 60;
    private const int PatternLength = 525;
    private const int AutomaticWarmupSeconds = 5;
    // 재현 기준 206.7906초를 60Hz host tick 수로 반올림합니다.
    private const double MeasurementReferenceSeconds = 206.7906;
    private static readonly bool StartAutomatically = Array.Exists(Environment.GetCommandLineArgs(),
        argument => string.Equals(argument, "-test-movement-input", StringComparison.OrdinalIgnoreCase));
    private static readonly (string Name, Vector2 Move, int EndTick, int JumpTick)[] Steps =
    {
        ("forward", Vector2.up, 120, 36),
        ("right", Vector2.right, 210, -1),
        ("idle-jump", Vector2.zero, 300, 228),
        ("back", Vector2.down, 420, 336),
        ("left", Vector2.left, 510, -1),
        ("idle", Vector2.zero, PatternLength, -1),
    };

    private bool _running;
    private bool _automaticRunPending = StartAutomatically;
    private uint? _warmupStartTick;
    private uint _startTick;
    private uint _endTickExclusive;
    private uint _latestTick;
    private long _lastStep = -1;
    private long _lastJumpStep = -1;

    public static long MeasurementStartedAt { get; private set; }
    public static long MeasurementEndsAt { get; private set; }
    public static uint MeasurementStartHostTick { get; private set; }
    public static uint MeasurementEndHostTick { get; private set; }
    public static uint MeasurementHostTickCount { get; private set; }
    public static bool MeasurementCompleted { get; private set; }

    public static bool IsMeasurementTick(uint hostTick) =>
        MeasurementStartedAt > 0 &&
        !HostTick.IsNewer(MeasurementStartHostTick, hostTick) &&
        HostTick.IsNewer(MeasurementEndHostTick, hostTick);

    public PlayerInputFrame Apply(
        in PlayerInputFrame input, uint hostTick, ushort simulationHz, bool canMove)
    {
        if (Keyboard.current?.f10Key.wasPressedThisFrame == true)
        {
            _automaticRunPending = false;
            if (_running)
            {
                Stop(hostTick, reachedTarget: false);
                return input;
            }

            Start(hostTick, simulationHz, automatic: false);
        }
        else if (_automaticRunPending && canMove && simulationHz > 0)
        {
            _warmupStartTick ??= hostTick;
            if (unchecked((int)(hostTick - _warmupStartTick.Value)) >= AutomaticWarmupSeconds * simulationHz)
            {
                _automaticRunPending = false;
                Start(hostTick, simulationHz, automatic: true);
            }
        }

        if (!_running || simulationHz == 0) return input;

        if (HostTick.IsNewer(hostTick, _latestTick)) _latestTick = hostTick;
        if (HasReached(hostTick, _endTickExclusive))
        {
            Stop(hostTick, reachedTarget: true);
            return input;
        }

        long elapsed = unchecked(_latestTick - _startTick) * (long)PatternTickRate / simulationHz;

        int patternTick = (int)(elapsed % PatternLength);
        int stepIndex = 0;
        while (patternTick >= Steps[stepIndex].EndTick) stepIndex++;

        var step = Steps[stepIndex];
        long stepNumber = elapsed / PatternLength * Steps.Length + stepIndex;
        if (stepNumber != _lastStep)
        {
            _lastStep = stepNumber;
            Log($"event=step name={step.Name} hostTick={_latestTick}");
        }

        bool jump = step.JumpTick >= 0 && patternTick >= step.JumpTick && stepNumber != _lastJumpStep;
        if (jump)
        {
            _lastJumpStep = stepNumber;
            if (canMove) Log($"event=jump name={step.Name} hostTick={_latestTick}");
        }

        if (!canMove) return input;

        const ePlayerInputAction replaced = ePlayerInputAction.Jump | ePlayerInputAction.Run;
        return new PlayerInputFrame(
            step.Move,
            (input.Down & ~replaced) | (jump ? ePlayerInputAction.Jump : ePlayerInputAction.None),
            input.Pressing & ~replaced,
            input.Up & ~replaced);
    }

    public void Stop()
    {
        _warmupStartTick = null;
        Stop(_latestTick, reachedTarget: false);
    }

    private void Start(uint hostTick, ushort simulationHz, bool automatic)
    {
        _running = true;
        _startTick = _latestTick = hostTick;
        MeasurementStartHostTick = hostTick;
        MeasurementHostTickCount = (uint)Math.Max(1,
            Math.Round(MeasurementReferenceSeconds * simulationHz));
        _endTickExclusive = unchecked(hostTick + MeasurementHostTickCount);
        MeasurementEndHostTick = _endTickExclusive;
        MeasurementCompleted = false;
        _lastStep = _lastJumpStep = -1;
        MeasurementStartedAt = Stopwatch.GetTimestamp();
        MeasurementEndsAt = 0;
        Log($"event=start hostTick={hostTick} targetHostTick={_endTickExclusive} " +
            $"targetHostTicks={MeasurementHostTickCount} simulationHz={simulationHz} " +
            $"automatic={(automatic ? 1 : 0)} measurementStart={MeasurementStartedAt} " +
            $"monotonicHz={Stopwatch.Frequency}");
    }

    private void Stop(uint hostTick, bool reachedTarget)
    {
        _warmupStartTick = null;
        if (!_running) return;
        _running = false;
        _latestTick = hostTick;
        MeasurementCompleted = reachedTarget;
        MeasurementEndHostTick = reachedTarget ? _endTickExclusive : hostTick;
        MeasurementEndsAt = Stopwatch.GetTimestamp();
        uint completedTicks = unchecked(MeasurementEndHostTick - MeasurementStartHostTick);
        Log($"event=stop hostTick={hostTick} startHostTick={MeasurementStartHostTick} " +
            $"endHostTickExclusive={MeasurementEndHostTick} hostTicks={completedTicks} " +
            $"complete={(MeasurementCompleted ? 1 : 0)} measurementStart={MeasurementStartedAt} " +
            $"measurementEnd={MeasurementEndsAt} monotonicHz={Stopwatch.Frequency}");
    }

    private static bool HasReached(uint hostTick, uint targetTick) =>
        !HostTick.IsNewer(targetTick, hostTick);

    private static void Log(string message) =>
        UnityEngine.Debug.LogFormat(
            LogType.Log, LogOption.NoStacktrace, null, "[test-input] utc={0:O} monotonicTicks={1} {2}",
            DateTime.UtcNow, Stopwatch.GetTimestamp(), message);
}
#endif
