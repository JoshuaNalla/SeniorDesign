namespace SeniorDesign.src.VideoCollection.Livestream.Ble;

/// <summary>
/// Splits a GoPro BLE message into 20-byte packets and adds the length header the camera expects.
/// See "Packet Headers" in the Open GoPro BLE spec.
///
/// The first packet starts with one of three headers (top bit 0):
///   general     0b000LLLLL                   messages up to 31 bytes
///   extended-13 0b001LLLLL LLLLLLLL          up to 8191 bytes
///   extended-16 0b01000000 LLLLLLLL LLLLLLLL up to 65535 bytes
/// Every later packet starts with a continuation byte (top bit 1).
/// </summary>
public static class BlePacketFramer
{
    public const int MaxPacketLength = 20;
    private const byte ContinuationHeader = 0x80;

    public static IReadOnlyList<byte[]> Fragment(ReadOnlySpan<byte> message)
    {
        if (message.Length > ushort.MaxValue)
            throw new ArgumentException($"A GoPro BLE message can be at most {ushort.MaxValue} bytes.", nameof(message));

        byte[] header = message.Length switch
        {
            < 32 => [(byte)message.Length],
            < 8192 => [(byte)(0x20 | (message.Length >> 8)), (byte)message.Length],
            _ => [0x40, (byte)(message.Length >> 8), (byte)message.Length],
        };

        var packets = new List<byte[]>();
        var first = Math.Min(MaxPacketLength - header.Length, message.Length);
        packets.Add([.. header, .. message[..first]]);

        for (var offset = first; offset < message.Length; offset += MaxPacketLength - 1)
        {
            var chunk = message.Slice(offset, Math.Min(MaxPacketLength - 1, message.Length - offset));
            packets.Add([ContinuationHeader, .. chunk]);
        }

        return packets;
    }
}

/// <summary>
/// Rebuilds complete messages from the packets one notify characteristic sends.
/// Use one accumulator per characteristic, because packets from different characteristics can interleave.
/// </summary>
public sealed class BlePacketAccumulator
{
    private readonly List<byte> _buffer = new();
    private int _remaining;
    private bool _inMessage;

    /// <summary>Adds a packet. Returns the whole message once its last packet arrives, otherwise null.</summary>
    public byte[]? Add(ReadOnlySpan<byte> packet)
    {
        if (packet.IsEmpty) return null;

        ReadOnlySpan<byte> payload;
        if ((packet[0] & 0x80) != 0)
        {
            // A continuation packet with no start packet before it can't be placed, so drop it.
            if (!_inMessage) return null;
            payload = packet[1..];
        }
        else
        {
            _buffer.Clear();
            _inMessage = true;
            switch ((packet[0] >> 5) & 0b11)
            {
                case 0b00:
                    _remaining = packet[0] & 0x1F;
                    payload = packet[1..];
                    break;
                case 0b01:
                    if (packet.Length < 2) return Reset();
                    _remaining = ((packet[0] & 0x1F) << 8) | packet[1];
                    payload = packet[2..];
                    break;
                case 0b10:
                    if (packet.Length < 3) return Reset();
                    _remaining = (packet[1] << 8) | packet[2];
                    payload = packet[3..];
                    break;
                default:
                    return Reset();
            }
        }

        var take = Math.Min(payload.Length, _remaining);
        foreach (var b in payload[..take]) _buffer.Add(b);
        _remaining -= take;

        if (_remaining > 0) return null;

        var message = _buffer.ToArray();
        Reset();
        return message;
    }

    private byte[]? Reset()
    {
        _buffer.Clear();
        _remaining = 0;
        _inMessage = false;
        return null;
    }
}
