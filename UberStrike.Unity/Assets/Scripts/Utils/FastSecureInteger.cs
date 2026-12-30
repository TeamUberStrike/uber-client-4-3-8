using Cmune.Realtime.Common.Security;

// All of the value is encrypted; a plain part next to it could be changed by a cheat.
class FastSecureInteger
{
    private readonly SecureMemory<int> secureValue = new SecureMemory<int>(0);

    public FastSecureInteger(int value)
    {
        Value = value;
    }

    public void Decrement(int value)
    {
        Value -= value;
    }

    public void Increment(int value)
    {
        Value += value;
    }

    public int Value
    {
        get { return secureValue.ReadData(true); }
        set { secureValue.WriteData(value); }
    }

    public override string ToString()
    {
        return Value.ToString();
    }
}
