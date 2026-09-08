using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// <c>WorldCommandRequest</c>(7011)를 보내고 <c>WorldCommandResponse</c>(7015)를 기다립니다.
/// </summary>
/// <remarks>
/// <para>
/// <c>DrawingService</c>에 이미 같은 일을 하는 비공개 경로가 있지만 그것을 쓰지 않습니다.
/// 그쪽은 캔버스 편집 허가에 맞춰진 상태 기계(리스·재동기화)를 함께 들고 있어, 평가
/// 제출이 거기에 얹히면 두 기능이 같은 <c>_pending</c>을 공유하게 됩니다. 그러면 한쪽의
/// 타임아웃 정책을 바꾸는 것이 다른 쪽 동작을 바꿉니다.
/// </para>
/// <para>
/// 대신 여기서 <b>requestId 발급을 한곳으로 모읍니다.</b> 같은 명령을 다시 보낼 때
/// 같은 ID를 재사용할 수 있어야 호스트가 표를 두 번 세지 않기 때문입니다 — 그 판단은
/// 부르는 쪽(<see cref="ReviewService"/>)이 하고, 여기서는 요청한 ID를 그대로 씁니다.
/// </para>
/// <para>
/// 서버에 <c>7011~7016</c> relay가 아직 없어(안건 2 미결) 지금은 응답이 오지 않고
/// 타임아웃됩니다. 그 상태를 예외로 만들지 않고 <c>false</c>로 돌려주는 것은 의도입니다 —
/// 화면이 "확정 대기"로 남고, 서버가 붙는 순간 같은 코드가 그대로 동작합니다.
/// </para>
/// </remarks>
public sealed class HostWorldCommandSender : IDisposable
{
    private readonly INetworkClient _tcp;
    private readonly IHostAuthoritySession _session;
    private readonly Dictionary<ulong, TaskCompletionSource<DrawingError>> _pending =
        new Dictionary<ulong, TaskCompletionSource<DrawingError>>();
    private readonly IDisposable _subscription;

    private ulong _nextRequestIdentifier = 1;
    private bool _disposed;

    public HostWorldCommandSender(INetworkClient tcp, IHostAuthoritySession session)
    {
        _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _subscription = _tcp.Messages.Subscribe<WorldCommandResponse>(OnResponse);
    }

    /// <summary>보낸 명령 수입니다. 진단용입니다.</summary>
    public int SentCount { get; private set; }

    /// <summary>응답을 받지 못해 타임아웃된 명령 수입니다.</summary>
    public int TimedOutCount { get; private set; }

    /// <summary>다음 요청 ID를 발급합니다.</summary>
    public ulong AllocateRequestIdentifier() => _nextRequestIdentifier++;

    /// <summary>
    /// 명령을 보내고 결과를 기다립니다.
    /// </summary>
    /// <param name="requestIdentifier">
    /// 0이면 새로 발급합니다. 재전송이면 앞서 쓴 값을 그대로 넘겨 주세요 — 그래야
    /// 호스트가 같은 명령으로 알아봅니다.
    /// </param>
    public async Task<bool> SendAsync(
        ushort commandKind, byte[] payload, TimeSpan timeout,
        CancellationToken cancellationToken = default, ulong requestIdentifier = 0UL)
    {
        if (_disposed || !_session.HasWorld) return false;

        ulong identifier =
            requestIdentifier != 0UL ? requestIdentifier : AllocateRequestIdentifier();

        TaskCompletionSource<DrawingError> completion =
            new TaskCompletionSource<DrawingError>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[identifier] = completion;

        try
        {
            await _tcp.SendAsync(new WorldCommandRequest
            {
                World = _session.World,
                RequestId = identifier,
                InputTick = _session.EstimatedHostTick,
                Kind = commandKind,
                Payload = payload ?? Array.Empty<byte>()
            }, cancellationToken).ConfigureAwait(false);

            SentCount++;

            Task finished = await Task.WhenAny(
                completion.Task, Task.Delay(timeout, cancellationToken)).ConfigureAwait(false);

            if (finished != completion.Task)
            {
                TimedOutCount++;
                return false;
            }

            return completion.Task.Result == DrawingError.None;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception)
        {
            // 연결이 끊긴 경우입니다. 부르는 쪽은 "닿지 않았다"만 알면 되고, 재시도
            // 정책은 기능마다 다르므로 여기서 정하지 않습니다.
            return false;
        }
        finally
        {
            _pending.Remove(identifier);
        }
    }

    private void OnResponse(WorldCommandResponse response)
    {
        if (response == null || !_session.Accepts(response.World)) return;
        if (!_pending.TryGetValue(response.RequestId, out var completion)) return;

        completion.TrySetResult(response.Result);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _subscription?.Dispose();

        // 기다리는 쪽을 영원히 붙잡아 두지 않습니다.
        foreach (var completion in _pending.Values)
        {
            completion.TrySetResult(DrawingError.Disconnected);
        }

        _pending.Clear();
    }
}
