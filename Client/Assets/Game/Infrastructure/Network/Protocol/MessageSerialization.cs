using System;
using System.Collections.Generic;

public interface IMessageRegistry
{
    MessageId GetId<TMessage>() where TMessage : INetworkMessage;
    MessageId GetId(Type type);
    byte[] Serialize(INetworkMessage message);
    INetworkMessage Deserialize(MessageId id, ReadOnlySpan<byte> payload);
}

public sealed class MessageRegistry : IMessageRegistry
{
    private readonly Dictionary<Type, MessageId> _idsByType = new();
    private readonly Dictionary<Type, Func<INetworkMessage, byte[]>> _encodersByType = new();
    private readonly Dictionary<MessageId, Func<ReadOnlyMemory<byte>, INetworkMessage>> _decodersById = new();

    public MessageRegistry Register<TMessage>(MessageId id, IPayloadCodec<TMessage> codec)
        where TMessage : class, INetworkMessage
    {
        if (codec == null) throw new ArgumentNullException(nameof(codec));
        Type type = typeof(TMessage);
        if (_idsByType.ContainsKey(type)) throw new InvalidOperationException($"Message type already registered: {type.Name}");
        if (_decodersById.ContainsKey(id)) throw new InvalidOperationException($"Message id already registered: {id}");
        _idsByType.Add(type, id);
        _encodersByType.Add(type, message => codec.Encode((TMessage)message));
        _decodersById.Add(id, payload => codec.Decode(payload));
        return this;
    }

    public MessageId GetId<TMessage>() where TMessage : INetworkMessage => GetId(typeof(TMessage));
    public MessageId GetId(Type type) => _idsByType.TryGetValue(type, out MessageId id)
        ? id : throw new InvalidOperationException($"Unregistered message type: {type.Name}");

    public byte[] Serialize(INetworkMessage message)
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        Type type = message.GetType();
        if (!_encodersByType.TryGetValue(type, out Func<INetworkMessage, byte[]> encode))
            throw new InvalidOperationException($"Unregistered message type: {type.Name}");
        return encode(message);
    }

    public INetworkMessage Deserialize(MessageId id, ReadOnlySpan<byte> payload)
    {
        if (!_decodersById.TryGetValue(id, out Func<ReadOnlyMemory<byte>, INetworkMessage> decode))
            throw new ProtocolViolationException($"Unregistered message id: {id}");
        return decode(payload.ToArray());
    }

    public static MessageRegistry CreateDefault() => new MessageRegistry()
        .Register(MessageId.C2S_ExamplePayload, new ExamplePayloadCodec());
}

public interface IMessageSerializer
{
    byte[] Serialize<TMessage>(TMessage message) where TMessage : INetworkMessage;
    INetworkMessage Deserialize(MessageId id, ReadOnlySpan<byte> payload);
}

public sealed class BinaryMessageSerializer : IMessageSerializer
{
    private readonly IMessageRegistry _registry;

    public BinaryMessageSerializer(IMessageRegistry registry) =>
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));

    public byte[] Serialize<TMessage>(TMessage message) where TMessage : INetworkMessage
    {
        if (message == null) throw new ArgumentNullException(nameof(message));
        try { return _registry.Serialize(message); }
        catch (NetworkException) { throw; }
        catch (Exception exception)
        {
            throw new NetworkException(new NetworkError(NetworkErrorKind.SerializationFailure,
                $"Failed to serialize {message.GetType().Name}.", exception));
        }
    }

    public INetworkMessage Deserialize(MessageId id, ReadOnlySpan<byte> payload)
    {
        try { return _registry.Deserialize(id, payload); }
        catch (NetworkException) { throw; }
        catch (Exception exception)
        {
            throw new NetworkException(new NetworkError(NetworkErrorKind.SerializationFailure,
                $"Failed to deserialize {id}.", exception));
        }
    }
}
