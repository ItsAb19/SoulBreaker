using System;
using System.Collections.Generic;
using UnityEngine;

public readonly struct SoulHit
{
    public readonly GameObject Source;
    public readonly int Damage;
    public readonly int Direction;

    public SoulHit(GameObject source, int damage, int direction)
    {
        Source = source;
        Damage = damage;
        Direction = direction;
    }
}

public interface ISoulHitReceiver
{
    // Return true only for a damaging hit. Hit-stop depends on this result.
    bool ReceiveHit(SoulHit hit);
}

[DisallowMultipleComponent]
public sealed class SoulBreakerCombat : MonoBehaviour, ISoulHitReceiver
{
    public event Action<SoulHit> Damaged;
    public event Action<SoulHit> Parried;

    readonly List<Collider2D> contacts = new List<Collider2D>(16);
    readonly HashSet<ISoulHitReceiver> touched = new HashSet<ISoulHitReceiver>(16);
    readonly ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
    SoulBreakerPlayer player;
    Rigidbody2D body;

    void Awake()
    {
        TryGetComponent(out player);
        TryGetComponent(out body);
    }

    public void BeginSwing() => touched.Clear();

    public bool Strike(int facing, KatanaMove move, float fromFrame, float toFrame)
    {
        KatanaClip clip = KatanaMoves.Get(move);
        if (clip.damage <= 0 || facing == 0) return false;
        // Trace the blade from guard to tip, including subframes on slow machines.
        float a = Mathf.Max(fromFrame,clip.active);
        float b = Mathf.Min(toFrame,clip.recovery);
        Vector2 origin = body ? body.position : (Vector2)transform.position;
        int steps = Mathf.Max(1,Mathf.CeilToInt((b-a)*4));
        bool landed = false;
        for (int i=0; i<=steps; i++)
        {
            KatanaPose pose = KatanaPose.Sample(move,Mathf.Lerp(a,b,i/(float)steps));
            var hilt = ToWorld(pose.Steel(7),facing,origin);
            var tip = ToWorld(pose.Steel(39),facing,origin);
            Vector2 delta = tip-hilt;
            const float thickness = .23f;
            Physics2D.OverlapCapsule((hilt+tip)*.5f, new Vector2(delta.magnitude+thickness,thickness),
                CapsuleDirection2D.Horizontal, Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg, filter, contacts);
            landed |= Dispatch(facing,clip.damage);
        }
        return landed;
    }

    static Vector2 ToWorld(Vector2 p,int facing,Vector2 origin) =>
        origin + new Vector2((p.x-40)*facing,62-p.y)/KatanaMoves.PixelsPerUnit;

    bool Dispatch(int facing, int damage)
    {
        var hit = new SoulHit(gameObject, damage, facing);
        bool landed = false;
        foreach (var contact in contacts)
        {
            if (!contact || contact.transform.IsChildOf(transform)) continue;
            var target = contact.GetComponentInParent<ISoulHitReceiver>();
            if (target == null || target is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;

            // Count a block or dodge once too, even if the blade overlaps several hurtboxes.
            if (touched.Add(target))
                landed |= target.ReceiveHit(hit);
        }
        return landed;
    }

    public bool ReceiveHit(SoulHit hit)
    {
        if (!isActiveAndEnabled || hit.Damage <= 0 || hit.Source == gameObject) return false;
        if (player && player.IsInvulnerable) return false;
        if (player && player.IsParrying)
        {
            player.ConfirmParry();
            Parried?.Invoke(hit);
            return false;
        }
        Damaged?.Invoke(hit);
        return true;
    }
}
