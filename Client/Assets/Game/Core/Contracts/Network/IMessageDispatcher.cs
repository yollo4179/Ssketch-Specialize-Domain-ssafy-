using System;

public interface IMessageDispatcher
{
    IDisposable Subscribe<TMessage>(Action<TMessage> handler)
        where TMessage : class, INetworkMessage;

    IDisposable Subscribe<TMessage>(object owner, Action<TMessage> handler)
        where TMessage : class, INetworkMessage;
}

internal interface IMessagePublisher
{
    void Publish(INetworkMessage message);
}
