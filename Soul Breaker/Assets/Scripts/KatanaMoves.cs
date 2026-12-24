// Frame numbers are zero-based. Every window is [start, end).
public enum KatanaMove { Idle, Run, Jump, Fall, Land, Light1, Light2, Light3, Heavy, Dodge, Parry }

public readonly struct KatanaClip
{
    public readonly int frames, fps, active, recovery, chain, damage;
    public readonly bool loop;
    public float Duration => (float)frames / fps;
    public bool Active(int frame) => frame >= active && frame < recovery;

    public KatanaClip(int frames, int fps, bool loop = false, int active = -1,
        int recovery = -1, int chain = -1, int damage = 0)
    {
        this.frames = frames;
        this.fps = fps;
        this.loop = loop;
        this.active = active;
        this.recovery = recovery;
        this.chain = chain;
        this.damage = damage;
    }
}

// Shared by gameplay, the pixel renderer and the sprite-sheet exporter.
public static class KatanaMoves
{
    public static int StartIndex(KatanaMove move)
    {
        int index = 0;
        for (int i=0; i<(int)move; i++) index += Get((KatanaMove)i).frames;
        return index;
    }

    public const float Buffer = .150f, Coyote = .09f, HitStop = .066f;
    public const float StepIn = .055f, StepOut = .055f, Blend = .066f;
    public const float JumpHeight = 2f, RunSpeed = 6.25f, DodgeDistance = 2.1f;
    public const float PixelsPerUnit = 32f;

    public static KatanaClip Get(KatanaMove move) => move switch
    {
        KatanaMove.Idle   => new KatanaClip(36, 24, true),
        KatanaMove.Run    => new KatanaClip(24, 48, true),
        KatanaMove.Jump   => new KatanaClip(16, 48),
        KatanaMove.Fall   => new KatanaClip(16, 48),
        KatanaMove.Land   => new KatanaClip(6, 48),
        KatanaMove.Light1 => new KatanaClip(20, 60, active: 6, recovery: 11, chain: 12, damage: 10),
        KatanaMove.Light2 => new KatanaClip(22, 60, active: 6, recovery: 12, chain: 13, damage: 12),
        KatanaMove.Light3 => new KatanaClip(29, 60, active: 9, recovery: 16, damage: 18),
        KatanaMove.Heavy  => new KatanaClip(42, 60, active: 16, recovery: 24, damage: 30),
        KatanaMove.Dodge  => new KatanaClip(22, 60, active: 3, recovery: 15),
        KatanaMove.Parry  => new KatanaClip(18, 60, active: 2, recovery: 10),
        _ => throw new System.ArgumentOutOfRangeException(nameof(move))
    };
}
