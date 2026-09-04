using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>
/// 네트워크 테스트 공용 도구입니다.
///
/// <see cref="INetworkClient"/>는 수신 메시지를 <see cref="INetworkClient.Pump"/>에서만
/// 전달하므로, 비동기 요청을 그냥 <c>Wait()</c>하면 응답이 영원히 오지 않습니다. 게다가 Unity의
/// SynchronizationContext는 <c>await</c> 연속을 에디터 루프에 올리므로 메인 스레드를 블로킹하면
/// 교착됩니다. 그래서 작업은 스레드풀에서 돌리고(<see cref="Task.Run(Func{Task})"/>) 메인
/// 스레드는 Pump를 계속 돌립니다 — 실제 앱에서 <c>GameInstance.Update()</c>가 하는 일과 같습니다.
/// </summary>
internal static class NetworkTestPump
{
    public static T Run<T>(INetworkClient client, Func<Task<T>> action, int timeoutMilliseconds = 5000)
    {
        Task<T> task = Task.Run(action);
        Until(client, () => task.IsCompleted, timeoutMilliseconds);
        if (!task.IsCompleted) Assert.Fail($"{timeoutMilliseconds}ms 안에 끝나지 않았다.");
        return task.GetAwaiter().GetResult();
    }

    public static void Run(INetworkClient client, Func<Task> action, int timeoutMilliseconds = 5000)
    {
        Task task = Task.Run(action);
        Until(client, () => task.IsCompleted, timeoutMilliseconds);
        if (!task.IsCompleted) Assert.Fail($"{timeoutMilliseconds}ms 안에 끝나지 않았다.");
        task.GetAwaiter().GetResult();
    }

    /// <summary>작업을 시작만 하고 완료를 기다리지 않습니다. 완료 전에 다른 조작(연결 종료 등)을
    /// 끼워 넣어야 하는 시험에 씁니다.</summary>
    public static Task<T> Start<T>(Func<Task<T>> action) => Task.Run(action);

    public static void Until(INetworkClient client, Func<bool> condition, int timeoutMilliseconds = 5000)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        while (!condition() && stopwatch.ElapsedMilliseconds < timeoutMilliseconds)
        {
            client.Pump();
            Thread.Sleep(2);
        }

        client.Pump();
    }

    public static void For(INetworkClient client, int milliseconds)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < milliseconds)
        {
            client.Pump();
            Thread.Sleep(2);
        }
    }

    /// <summary>Pump를 <b>부르지 않고</b> 기다립니다 — "Pump 전에는 handler가 안 불린다"를 시험할 때.</summary>
    public static void WithoutPump(int milliseconds) => Thread.Sleep(milliseconds);

    // ------------------------------------------------------------------ UDP
    //
    // IUdpNetworkClient는 INetworkClient를 구현하지 않습니다 — UDP 공개 계약에는
    // RequestAsync와 heartbeat가 없어야 하기 때문입니다(UDPNetworkStructure.md §3).
    // Pump 규칙은 같으므로 같은 도구를 오버로드로 제공합니다.

    public static void Run(IUdpNetworkClient client, Func<Task> action, int timeoutMilliseconds = 5000)
    {
        Task task = Task.Run(action);
        Until(client, () => task.IsCompleted, timeoutMilliseconds);
        if (!task.IsCompleted) Assert.Fail($"{timeoutMilliseconds}ms 안에 끝나지 않았다.");
        task.GetAwaiter().GetResult();
    }

    public static void Until(IUdpNetworkClient client, Func<bool> condition, int timeoutMilliseconds = 5000)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        while (!condition() && stopwatch.ElapsedMilliseconds < timeoutMilliseconds)
        {
            client.Pump();
            Thread.Sleep(2);
        }

        client.Pump();
    }

    public static void For(IUdpNetworkClient client, int milliseconds)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < milliseconds)
        {
            client.Pump();
            Thread.Sleep(2);
        }
    }
}
