using UnityEngine;
using static KatanaMove;
using static UnityEngine.Mathf;

// Pixel-space key poses. X points forward and Y points down. The sole is at y=62.
// Interpolate joints, then draw the limbs and rigid blade at native resolution.
public struct KatanaPose
{
    public struct Leg
    {
        public Vector2 knee, ankle;
        public float toe;
        public Leg(float x, float y, float heelX, float heelY, float angle = 0)
        {
            knee = new Vector2(x,y);
            ankle = new Vector2(heelX,heelY);
            toe = angle;
        }
        public static Leg Mix(Leg a, Leg b, float t) => new Leg {
            knee = Vector2.Lerp(a.knee, b.knee, t), ankle = Vector2.Lerp(a.ankle, b.ankle, t),
            toe = Lerp(a.toe, b.toe, t)
        };
    }

    public Vector2 hip, grip;
    public Leg near, far;
    public float lean, angle, turn, wave, drag, lift;
    public Vector2 Blade(float length) => grip + Axis(angle) * length;
    public Vector2 Steel(float length)
    {
        float curve = Max(0,length-10);
        return Blade(length) - Axis(angle+90) * (.004f*curve*curve);
    }
    public static Vector2 Axis(float degrees) => new Vector2(Cos(degrees*Deg2Rad), Sin(degrees*Deg2Rad));

    public static KatanaPose Mix(KatanaPose a, KatanaPose b, float t) => new KatanaPose {
        hip = Vector2.Lerp(a.hip,b.hip,t), grip = Vector2.Lerp(a.grip,b.grip,t),
        near = Leg.Mix(a.near,b.near,t), far = Leg.Mix(a.far,b.far,t),
        lean = Lerp(a.lean,b.lean,t), angle = Lerp(a.angle,b.angle,t), turn = Lerp(a.turn,b.turn,t),
        wave = LerpAngle(a.wave,b.wave,t), drag = Lerp(a.drag,b.drag,t), lift = Lerp(a.lift,b.lift,t)
    };

    // Foot contacts stay fixed throughout standing attacks.
    static KatanaPose Guard(float x, float y, float lean, float gx, float gy, float angle,
        float turn = 0, float drag = 0) => new KatanaPose {
        hip = new Vector2(x,y), grip = new Vector2(gx,gy), lean = lean, angle = angle, turn = turn,
        near = new Leg(29+(x-39)*.69f,49+(y-40)*.56f,23,57),
        far = new Leg(51+(x-39)*.65f,48+(y-40)*.56f,54,57),
        drag = drag, lift = drag*.4f
    };

    static readonly KatanaPose Ready = Guard(39,40,1,50,35,-37);
    static readonly KatanaPose Low = Guard(46,43,5,64,40,29,4,-6);
    static readonly KatanaPose High = Guard(41,38,2,55,21,-90,4,-4);
    static readonly KatanaPose Crouch = Guard(39,45,5,52,42,-18,1,-7);

    // Attack curves begin at the preceding link's exit. The active and recovery
    // boundaries in KatanaMoves retime these keys when their windows change.
    readonly struct Key
    {
        public readonly float time;
        public readonly KatanaPose pose;
        public Key(float t, KatanaPose p) { time = t; pose = p; }
    }

    static readonly Key[] First = {
        new(0,Ready), new(.6f,Guard(36,39,-2,51,26,-79,1,4)),
        new(1,Guard(37,38,-1,49,22,-108,3,1)),
        new(1.32f,Guard(41,39,3,59,22,-66,5,-5)),
        new(1.7f,Guard(46,42,6,67,33,3,6,-10)),
        new(2,Guard(47,43,6,66,40,26,5,-9)),
        new(2.12f,Low), new(2.5f,Guard(42,42,3,56,40,9,2,4)), new(3,Ready)
    };
    static readonly Key[] ReturnCut = {
        new(0,Low), new(.55f,Guard(43,44,4,57,42,33,0,-1)),
        new(1,Guard(42,44,3,54,43,28,-1,4)),
        new(1.32f,Guard(46,42,5,66,38,11,4,0)),
        new(1.7f,Guard(45,39,4,66,26,-46,5,6)),
        new(2,Guard(42,38,2,57,21,-84,4,-2)),
        new(2.1f,High), new(2.48f,Guard(38,39,-1,52,25,-77,2,-4)), new(3,Ready)
    };
    static readonly Key[] Finisher = {
        new(0,High), new(.55f,Guard(35,37,-2,43,19,-138,5,3)),
        new(.8f,Guard(34,38,-3,40,20,-155,4,6)),
        new(1,Guard(36,38,0,45,19,-139,5,2)),
        new(1.35f,Guard(43,38,4,60,21,-76,6,-6)),
        new(1.67f,Guard(48,41,7,71,30,-7,6,-12)),
        new(2,Guard(49,45,7,71,41,31,6,-10)),
        new(2.22f,Guard(47,46,6,66,44,32,5,-3)),
        new(2.58f,Guard(41,43,4,55,41,5,1,5)), new(3,Ready)
    };
    static readonly Key[] Charged = {
        new(0,Ready), new(.25f,Guard(37,42,-1,51,32,-61,1,5)),
        new(.56f,Guard(33,40,-3,43,23,-117,4,7)),
        new(.83f,Guard(32,38,-4,36,20,-157,4,1)),
        new(1,Guard(35,37,-1,41,18,-145,5,-4)),
        new(1.31f,Guard(42,38,3,56,19,-93,5,-8)),
        new(1.65f,Guard(49,42,7,72,31,-4,6,-13)),
        new(2,Guard(50,46,7,72,42,32,5,-9)),
        new(2.19f,Guard(48,46,6,68,44,31,5,-4)),
        new(2.44f,Guard(44,45,4,58,44,21,3,4)),
        new(2.78f,Guard(40,41,2,50,38,-20,1,3)), new(3,Ready)
    };
    static readonly Key[] Deflect = {
        new(0,Ready), new(1,Guard(40,42,1,54,32,-65,4,1)),
        new(1.28f,Guard(42,41,2,59,29,-76,6,-5)),
        new(2,Guard(39,42,1,54,33,-73,3,-1)),
        new(2.5f,Guard(38,41,0,51,34,-55,1,3)), new(3,Ready)
    };
    static readonly Key[] Evade = {
        new(0,Ready), new(1,Guard(37,46,5,51,43,-14,0,3)),
        new(1.35f,Guard(40,48,10,54,47,-2,0,-9)),
        new(1.78f,Guard(41,47,11,55,46,-6,1,-11)),
        new(2,Guard(42,46,8,54,45,-10,1,-8)),
        new(2.35f,Crouch), new(3,Ready)
    };

    static readonly Leg[] Step = {
        new(52,47,55,57), new(52,48,50,57), new(49,49,45,57), new(46,49,40,57),
        new(42,49,35,57), new(38,49,30,57), new(34,49,25,56,9), new(31,48,21,54,24),
        new(29,47,18,51,36), new(29,46,17,47,47), new(31,46,18,44,58), new(34,47,21,43,67),
        new(39,48,26,44,64), new(44,47,32,46,56), new(49,44,39,47,48), new(52,42,46,48,35),
        new(54,41,52,49,18), new(54,41,57,50,3), new(54,42,60,52,-12), new(53,44,59,55,-9)
    };

    static Leg Stride(float t)
    {
        float s = Repeat(t,1) * Step.Length;
        int i = FloorToInt(s);
        return Leg.Mix(Step[i%Step.Length],Step[(i+1)%Step.Length],s-i);
    }

    static KatanaPose Air(float t)
    {
        var p = Guard(39,39,4,51,36,-31);
        float tuck = Sin(t*PI);
        p.hip.y -= 2*tuck;
        p.grip += new Vector2(3*tuck,-5*tuck);
        p.angle += 12*t-20*tuck;
        p.near = Leg.Mix(new Leg(31,50,23,56,3),new Leg(38,48,26,46,62),tuck);
        p.far = Leg.Mix(new Leg(51,48,54,56),new Leg(54,37,50,49,20),tuck);
        p.lift = 6*Cos(PI*t);
        p.drag = 12*Cos(PI*t);
        p.wave = 480*t;
        return p;
    }

    public static KatanaPose Sample(KatanaMove move, float frame)
    {
        var clip = KatanaMoves.Get(move);
        float t = frame / clip.frames;
        float phase = t*2*PI;
        if (move == Idle)
        {
            float breath = Cos(phase)-1;
            var p = Guard(39,40+breath,1,50,35+breath*.75f,-37+3*Sin(phase));
            p.wave = t*720;
            p.lift = Sin(2*phase)*1.5f;
            return p;
        }
        if (move == Run)
        {
            float y = 39+2.2f*Sin(2*phase);
            var p = Guard(39,y,7+Cos(phase),53-3*Cos(phase),y-3+2*Sin(phase),
                -20-5*Cos(phase)+3*Sin(2*phase),-2*Cos(phase),-4);
            p.near = Stride(t);
            p.far = Stride(t+.5f);
            p.wave = t*720;
            p.lift = -5-2*Sin(2*phase);
            return p;
        }
        if (move == Jump) return Air(.5f*t);
        if (move == Fall)
        {
            // On longer drops the body extends once while the trailing cloth keeps moving.
            var p = Air(.5f+.5f*Min(t,1));
            p.wave = 240 + 240*t;
            return p;
        }
        if (move == Land)
        {
            if (t < .28f) return Mix(Air(1),Crouch,t/.28f);
            return Mix(Crouch,Ready,(t-.28f)/.72f);
        }

        float time = frame < clip.active ? frame / clip.active :
            frame < clip.recovery ? 1+(frame-clip.active)/(clip.recovery-clip.active) :
            2+(frame-clip.recovery)/(clip.frames-clip.recovery);
        var keys = move switch {
            Light1 => First, Light2 => ReturnCut, Light3 => Finisher,
            Heavy => Charged, Dodge => Evade, _ => Deflect
        };
        int index = 1;
        while (index < keys.Length-1 && time > keys[index].time) index++;
        Key a = keys[index-1], b = keys[index];
        var result = Mix(a.pose,b.pose,InverseLerp(a.time,b.time,time));
        result.wave = t*360;
        if (move == Dodge)
        {
            float u = Sin(PI*Clamp01(time/2.4f));
            result.near = Leg.Mix(result.near,new Leg(31,51,17,49,36),u);
            result.far = Leg.Mix(result.far,new Leg(54,46,51,52,15),u);
        }
        return result;
    }
}
