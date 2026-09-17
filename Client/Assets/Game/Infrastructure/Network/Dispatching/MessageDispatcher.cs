using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 통신 메시지를 적절한 핸들러로 위임합니다.
/// </summary>
public sealed class MessageDispatcher : IMessageDispatcher, IMessagePublisher
{
    private readonly object _gate = new();
    private readonly Dictionary<Type, List<Entry>> _handlers = new();

    public IDisposable Subscribe<TMessage>(Action<TMessage> handler)
        where TMessage : class, INetworkMessage => Subscribe(null, handler);

    public IDisposable Subscribe<TMessage>(object owner, Action<TMessage> handler)
        where TMessage : class, INetworkMessage
    {
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        Entry entry = new Entry(owner, message => handler((TMessage)message));
        lock (_gate)
        {
            if (!_handlers.TryGetValue(typeof(TMessage), out List<Entry> entries))
            {
                entries = new List<Entry>();
                _handlers.Add(typeof(TMessage), entries);
            }
            entries.Add(entry);
        }
        return new Subscription(() => Remove(typeof(TMessage), entry));
    }

    void IMessagePublisher.Publish(INetworkMessage message)
    {
        if (message == null) return;
        Entry[] snapshot;
        lock (_gate)
        {
            if (!_handlers.TryGetValue(message.GetType(), out List<Entry> entries)) return;
            snapshot = entries.ToArray();
        }
        foreach (Entry entry in snapshot)
        {
            if (!entry.IsOwnerAlive)
            {
                // 문서(§8.1)는 "가짜 null에 기대지 말고 명시적으로 해제하라"고 정한다.
                // 안전망은 남기되 조용히 넘어가지는 않는다 — 해제를 잊은 자리가 드러나야
                // 나중에 "왜 핸들러가 안 불리지"로 시간을 쓰지 않는다.
                LogPrinter.LogWarning(
                    $"[Network] {message.GetType().Name} 구독자가 파괴된 채 남아 있어 자동 해제했습니다. " +
                    "소유자(OnDisable/OnDestroy)에서 구독 토큰을 직접 Dispose하세요.");
                Remove(message.GetType(), entry);
                continue;
            }
            try { entry.Handler(message); }
            catch (Exception exception) { LogPrinter.LogException(exception); }
        }
    }

    private void Remove(Type type, Entry entry)
    {
        lock (_gate)
        {
            if (!_handlers.TryGetValue(type, out List<Entry> entries)) return;
            entries.Remove(entry);
            if (entries.Count == 0) _handlers.Remove(type);
        }
    }

    private sealed class Entry
    {
        public Entry(object owner, Action<INetworkMessage> handler) { Owner = owner; Handler = handler; }
        public object Owner { get; }
        public Action<INetworkMessage> Handler { get; }
        public bool IsOwnerAlive => Owner == null || !(Owner is UnityEngine.Object unityOwner) || unityOwner != null;
    }
}

internal sealed class Subscription : IDisposable
{
    private Action _dispose;
    public Subscription(Action dispose) => _dispose = dispose;
    public void Dispose() => System.Threading.Interlocked.Exchange(ref _dispose, null)?.Invoke();
}

public sealed class CompositeSubscription : IDisposable
{
    private readonly List<IDisposable> _items = new();
    private bool _disposed;
    public void Add(IDisposable subscription)
    {
        if (subscription == null) throw new ArgumentNullException(nameof(subscription));
        if (_disposed) { subscription.Dispose(); return; }
        _items.Add(subscription);
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (IDisposable item in _items) item.Dispose();
        _items.Clear();
    }
}
