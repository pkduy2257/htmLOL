using System.Buffers;

namespace Moba.Server.Realtime;

/// <summary>
/// Reference-counted ArrayPool&lt;byte&gt; packet wrapper for 0-GC 60 Hz WebSocket fan-out [STEP-06B].
/// Returns the rented array to <see cref="ArrayPool{T}.Shared"/> strictly AFTER every target connection
/// (including simulated latency/jitter queues) finishes SendAsync.
/// </summary>
public sealed class PooledPacketBuffer
{
    private byte[]? rented;
    private readonly int length;
    private int refCount;

    public PooledPacketBuffer(byte[] rentedBuffer, int length)
    {
        rented = rentedBuffer;
        this.length = length;
        refCount = 1;
    }

    public int Length => length;

    public ReadOnlyMemory<byte> Memory
    {
        get
        {
            byte[]? buf = rented;
            return buf != null ? new ReadOnlyMemory<byte>(buf, 0, length) : ReadOnlyMemory<byte>.Empty;
        }
    }

    public bool TryAddRef()
    {
        while (true)
        {
            int current = Volatile.Read(ref refCount);
            if (current <= 0)
            {
                return false;
            }
            if (Interlocked.CompareExchange(ref refCount, current + 1, current) == current)
            {
                return true;
            }
        }
    }

    public void Release()
    {
        if (Interlocked.Decrement(ref refCount) == 0)
        {
            byte[]? toReturn = Interlocked.Exchange(ref rented, null);
            if (toReturn != null)
            {
                ArrayPool<byte>.Shared.Return(toReturn);
            }
        }
    }
}
