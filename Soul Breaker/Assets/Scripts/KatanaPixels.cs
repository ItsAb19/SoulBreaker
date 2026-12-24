using UnityEngine;
using static UnityEngine.Mathf;
using static KatanaPose;

// One native-pixel rasterizer for authored sheets and in-between poses. No resampling.
public sealed class KatanaPixels
{
    public const int Width = 160, Height = 112, PivotX = 64, PivotY = 16;
    public readonly Color32[] pixels = new Color32[Width*Height];
    public bool Clipped { get; private set; }
    readonly Color32[] colors = new Color32[128];

    public KatanaPixels()
    {
        void Ink(char key, uint rgb) => colors[key] = new Color32((byte)(rgb>>16), (byte)(rgb>>8), (byte)rgb, 255);
        Ink('K',0x07050e); Ink('d',0x181421); Ink('p',0x342d49); Ink('m',0x605978);
        Ink('s',0x939fbc); Ink('t',0xcbdbee); Ink('W',0xfffdf0);
        Ink('r',0x660723); Ink('R',0xb81834); Ink('v',0xfd3845); Ink('f',0xff886a);
        Ink('a',0xe29d7b); Ink('b',0xa55244); Ink('h',0xffdac1);
        Ink('G',0xab6417); Ink('g',0xffcd62);
        Ink('c',0x137284); Ink('C',0x42d9e8); Ink('I',0xc1fcff);
        Ink('e',0x616adc); Ink('l',0x6bd9ff);
        Ink('D',0x1c1922); Ink('P',0x453f4a);
    }

    static Vector2 V(float x, float y) => new Vector2(x,y);
    static Vector2 Perp(Vector2 d) => V(-d.y,d.x);

    void Pixel(int x, int y, char c)
    {
        x += PivotX-40;
        y = PivotY+61-y;
        if ((uint)x >= Width || (uint)y >= Height) { Clipped = true; return; }
        pixels[y*Width+x] = colors[c];
    }

    void Line(char c, Vector2 a, Vector2 b, float r = .55f)
    {
        Vector2 ab = b-a;
        if (r <= .6f)
        {
            int n = Max(1,CeilToInt(Max(Abs(ab.x),Abs(ab.y))));
            for (int i=0; i<=n; i++)
            {
                var p = a + ab*((float)i/n);
                Pixel(RoundToInt(p.x),RoundToInt(p.y),c);
            }
            return;
        }
        int x0 = CeilToInt(Min(a.x,b.x)-r), x1 = FloorToInt(Max(a.x,b.x)+r);
        int y0 = CeilToInt(Min(a.y,b.y)-r), y1 = FloorToInt(Max(a.y,b.y)+r);
        float inv = 1/Max(.00001f,ab.sqrMagnitude);
        for (int y=y0;y<=y1;y++)
        for (int x=x0;x<=x1;x++)
        {
            Vector2 ap = V(x,y)-a;
            float u = Clamp01(Vector2.Dot(ap,ab)*inv);
            if ((ap-u*ab).sqrMagnitude <= r*r) Pixel(x,y,c);
        }
    }

    void Dot(char c, Vector2 v, float r) => Line(c,v,v,r);

    void Boot(Vector2 hip, Leg leg, bool front)
    {
        Vector2 ankle = leg.ankle, knee = leg.knee;
        var foot = Axis(leg.toe);
        var down = Perp(foot);
        Vector2 heel = ankle-2*foot+2*down, toe = ankle+6*foot+2*down;
        Line('K', ankle,knee,3.8f);
        Line('p', ankle,knee,2.65f);
        Line('d', ankle,knee,1.65f);
        Line('K', heel,toe,2);
        Line('K', ankle,toe,2.2f);
        Line('d', heel,toe,1);
        Line('m', ankle,ankle+foot*4);
        Line('a', toe-foot*2,toe);
        var shin = (ankle-knee).normalized;
        var band = ankle-shin*3;
        var end = Perp(shin)*2.5f;
        Line('r',band-end,band+end,1.5f);
        Line(front?'v':'R',band-end,band+end*.7f,.9f);

        var thigh = (knee-hip).normalized;
        var top = Perp(thigh);
        if (top.y>0) top = -top;
        Line('K',hip,knee,6.2f);
        Line('d',hip,knee,5.05f);
        Line(front?'p':'d',hip+top,knee+top,3.5f);
        Line(front?'m':'p',hip+top*4,knee+top*4,1);
        Line(front?'s':'m',knee+top*4-thigh*2,knee+top*4);
        Line('K',knee-top*3,knee-thigh*4);
        Line('p',knee+thigh*2,knee-top*2);
    }

    void Tail(Vector2 start, int length, float phase, float drop, float size)
    {
        Vector2 previous = start;
        for (int j=0;j<=length;j++)
        {
            float u = j/(float)length;
            float y = start.y + u*drop + (.65f+u*2.7f)*Sin(phase-u*6);
            int x = RoundToInt(start.x)-j;
            float width = size*(1-u*u*u*u*u);
            int top = RoundToInt(y-width), bottom = RoundToInt(y+width);
            Line('K',V(x,top-1),V(x,bottom+1));
            for (int h=top;h<=bottom;h++)
                Pixel(x,h,h==top?'v':h>y+.6f?'r':'R');
            if (j>0 && width<1) Line('R',previous,V(x,y));
            previous = V(x,y);
        }
    }

    void Coat(KatanaPose p, Vector2 neck)
    {
        Vector2 hip=p.hip;
        var scabbard = hip+Axis(160+p.lean)*26;
        Line('K',hip,scabbard,2.7f);
        Line('p',hip,scabbard,1.6f);
        Line('d',hip,scabbard,1);
        Dot('G',scabbard,1.6f);
        Dot('g',scabbard+V(0,-1),.8f);

        Boot(hip+V(2,0),p.far,false);
        Boot(hip-V(2,0),p.near,true);
        var hem = hip+V(-6-p.lean*.56f,6);
        Line('K',hip,hem,5);
        Line('p',hip,hem,4);
        Line('R',hem+V(-3,1),hem+V(2,4));
        Line('K',hip,neck+V(0,4),9);
        Line('d',hip,neck+V(0,4),8);
        Line('p',neck+V(5,4),hip-V(2,0),2);
        Line('m',neck+V(5,4),neck+V(2,10));
        Line('g',neck+V(-1,8),neck+V(2,8));
        Line('r',hip-V(7,2),hip+V(7,0),2);
        Line('R',hip-V(7,3),hip+V(7,-1),1);
        var tip = hip+V(-p.lean*.8f+Sin(p.wave*Deg2Rad)*2,10-Abs(p.lean)*.44f);
        Line('r',hip,tip,2.6f);
        Line('R',hip,tip,1.65f);
        Line('v',hip,Vector2.Lerp(hip,tip,.6f));
        Line('r',neck-V(5,1),neck+V(9,1),3.5f);
        Line('R',neck-V(6,2),neck+V(9,0),2.25f);
        Line('v',neck-V(5,2),neck+V(1,-1));
    }

    void Head(KatanaPose p, bool ronin, Vector2 neck)
    {
        string[] rows = ronin ? Ronin : Fighter;
        int left = RoundToInt(neck.x) - (ronin ? 10 : 22);
        int top = RoundToInt(neck.y) - (ronin ? 22 : 23);
        for (int y=0;y<rows.Length;y++)
        for (int x=0;x<rows[y].Length;x++)
        {
            char ink = rows[y][x];
            if (ink=='.') continue;
            float weight = ronin ? (y<=11 ? Clamp01((13-x)/13f) : 0) : Clamp01((21-x)/21f);
            float swing = weight*(p.lift + 1.4f*Sin(p.wave*Deg2Rad-weight*3));
            Pixel(left+x,top+y+RoundToInt(swing),ink);
        }
    }

    void Arm(Vector2 joint, Vector2 hand, bool near, KatanaPose p)
    {
        Vector2 d = hand-joint;
        float bend = Clamp(6.7f-.22f*d.magnitude,1.2f,5);
        Vector2 elbow = joint+d*.47f + Perp(d.normalized)*(near ? bend : -bend);
        Vector2 forearm = (hand-elbow).normalized;
        Line('K',joint,elbow,4.6f);
        Line('p',joint,elbow,3.5f);
        Line('d',joint,elbow,2.1f);
        Line('K',elbow,hand,3.5f);
        Line(near?'h':'a',elbow,elbow+forearm*2,2.6f);
        Line('d',elbow+forearm*4,hand,2.7f);
        Line('m',elbow+forearm*4-V(0,1),hand-V(0,1));
        if (!near) return;
        int x = RoundToInt(joint.x), y = RoundToInt(joint.y);
        for (int j=-4;j<3;j++)
        {
            int w = j<0?6+j:6;
            char c = j switch { -4 or 2 => 'K', -3 => 't', -2 => 's', 1 => 'p', _ => 'm' };
            for (int i=-w;i<=w;i++) Pixel(x+i,y+j,Abs(i)==w?'K':c);
        }
        var charm = joint+V(-3+1.3f*Sin(p.wave*Deg2Rad),6);
        Line('m',joint+V(-3,2),charm);
        Dot('K',charm,3.2f);
        Dot('c',charm,2.5f);
        Dot('C',charm,1.7f);
        Dot('I',charm-V(0,1),.83f);
    }
    // Sweep the actual tip path, tapering as it ages. A miss never holds a pose.
    void Sweep(KatanaMove move, float frame)
    {
        var clip = KatanaMoves.Get(move);
        if (clip.damage == 0 || frame<clip.active || frame>=clip.recovery+3) return;
        bool power = move == KatanaMove.Heavy || move == KatanaMove.Light3;
        float tail = power ? 4.8f : 3.4f;
        float first = Max(clip.active-1,frame-tail);
        float last = Min(frame,clip.recovery);
        if (first >= last) return;
        // Layer whole ribbons from the outside in. Neighbouring radial samples
        // must never paint over one another's white highlights.
        for (int layer=0;layer<(power ? 5 : 4);layer++)
        {
            char c = layer switch { 0=>'e', 1=>'l', 2=>'W', 3=>'I', _=>'C' };
            Vector2 prev = default;
            for (int j=0;j<=96;j++)
            {
                float t = Lerp(first,last,j/96f);
                float u = 1-(frame-t)/tail;
                var p = Sample(move,t);
                float taper = Max(0,Sin(u*PI*.84f)) * Clamp01((t-clip.active+1)*.8f);
                float size = taper*(power ? 7 : 5);
                float radius = layer switch { 0=>size, 1=>size*.8f, 2=>size*.45f, _=>0 };
                float edge = layer switch { 0=>39, 1=>39, 2=>38.5f, 3=>41.5f, _=>28 };
                var at = p.Steel(edge-radius*.5f);
                if (j>0 && (layer<3 || taper>.45f))
                    Line(c,prev,at,Max(.55f,radius*.5f+(layer==0 ? 1 : .15f)));
                prev = at;
            }
        }
    }

    void Sword(KatanaPose p, bool lit)
    {
        var axis = Axis(p.angle);
        var normal = Perp(axis);
        for (int layer=0;layer<3;layer++)
        {
            char c = layer==0?'K':layer==1?(lit?'C':'s'):'W';
            float r = layer==0?2:layer==1?1.1f:.55f;
            Vector2 previous = p.Steel(7);
            for (int i=11;i<=39;i+=4)
            {
                var next = p.Steel(i);
                if (layer == 2) next += normal*.77f;
                Line(c,previous,next,r);
                previous=next;
            }
        }
        Line('K',p.Blade(-10),p.Blade(7),2);
        Line('p',p.Blade(-10),p.Blade(7),1);
        Dot('g',p.Blade(-10),1);
        var guard = p.Blade(7);
        Line('K',guard-4*normal,guard+4*normal,1.65f);
        Line('G',guard-4*normal,guard+4*normal,1);
        Line('g',guard-3*normal,guard);
        for (int j=0;j<2;j++)
        {
            var fist = p.Blade(j==0?-4:2.5f);
            Dot('K',fist,3.4f);
            Dot('a',fist,2.45f);
            Dot('h',fist-normal*.73f,1.8f);
        }
    }

    public void Draw(KatanaPose p, KatanaMove move, float frame, bool ronin, bool flash = false)
    {
        System.Array.Clear(pixels,0,pixels.Length);
        Clipped = false;
        var clip = KatanaMoves.Get(move);
        var neck = p.hip+V(p.lean*1.15f,-17);
        var joint = p.hip+V(p.lean-4+p.turn,-12);
        Tail(neck+V(-5,1),26,p.wave*Deg2Rad+1.35f,p.drag+6,2.25f);
        Tail(neck-V(4,0),34,p.wave*Deg2Rad,p.drag-4,3.5f);
        Arm(neck+V(4,5),p.Blade(3),false,p);
        Coat(p,neck);
        Head(p,ronin,neck);
        Arm(joint,p.Blade(-4),true,p);
        Sweep(move,frame);
        Sword(p,flash || clip.Active((int)frame) && move!=KatanaMove.Dodge);
        if (flash)
        {
            var at = p.Steel(26);
            Line('C',at-V(0,9),at+V(0,9));
            Line('W',at-V(8,0),at+V(8,0));
            Dot('W',at,3);
        }
    }

    // Native pixel stamps. Fighter uses the unobstructed profile in the supplied Player asset.
    static readonly string[] Fighter = {
        ".................KDD.........................",
        "..................KPD...........D............",
        "........DDDDDDDD...KPD.........DK............",
        ".........KKPPPPPDD.KPPD.......DK....KKKKKK...",
        "...........KDPPPPPDKDPD.......DK...DDDDKKKK..",
        "............KDDPPPPDDPPD.....DPK..DPDDK......",
        ".............KDDPPPPDDPD.....DPK.DPDDK.......",
        "..............KDDPPPPDPD.....DPK.KPDK.KDDD...",
        ".........DDDDDDKDDPPPDDD.DDDDDPPKPPKKKPPPPD..",
        "......DDDPPPPPPPPPDPPDgDDPPPPDPPDPDPPPDDKKKK.",
        "....DDPPPPPPPPPPPPPPDgKDPPPPPPPPPPPPPDKK....K",
        "...DPPPPDDDDDDPPPPPPDGKPPPPPPPPPPPPPDK.......",
        "..DPPKKKKKKKDDDDPPPDGKDPPPPPPPPPPPPDKKDD.....",
        ".KKKK...KKPPPPPPPPPDGKPPPPPPPPPPPPPPPPPPD....",
        "KK.....KPPPPPDDDDDDDbKDPPPPPDDKKDPPDDDPPPD...",
        "K.....KPPPPDDDDPPPDDbKDDDDDDDKabKDPPKKKDDPD..",
        ".....KPPPPDDDPPPDDDDbKDDDDDDKKaaKKDPPD.KKDPK.",
        "....KPPPDDDDPPDDDDDDKDDDDDDDbKKabKDDPPD..KDK.",
        "...KPPPDDDDPPDDDDDDDKDDDDDbKasKKaKKDDPD...KK.",
        "...KPPDDDKPPDDDDDDDKKDDDDbhbaWmKKb.KDPD...KK.",
        "..KPPDDKKPPDDDDDDDK.KKDDDbaahWddhb..KPD...K..",
        "..KPDDKKPPDDDDDDDK...KKDDDbahhhhhb..KDK......",
        ".KPPDK.KPDDDDDDDK.....KKDDDDahhhab..KK.......",
        ".KPDK.KPDDDKDDDDK....DDDPPPPDDaab...K........",
        ".KPK..KPDDDKDDDK.............................",
        ".KK...KDDDKKDDK..............................",
        ".K...KDDDDKKDDK..............................",
        ".K...KDDDK.KDK...............................",
        ".....KDDK..KDK...............................",
        ".....KDDK..KDK...............................",
        ".....KDDK..KDK...............................",
        ".....KDK....KK...............................",
        "......KK.....K...............................",
        "......KK.....................................",
        ".......K.....................................",
    };
    static readonly string[] Ronin = {
        "...............................",
        ".......KKKKKK..................",
        ".......KKKKKKKK................",
        ".........KpppKK................",
        ".....KKKKKKpppKK...............",
        "....KKpmmmppppKK...............",
        ".KK.KppppppppdpK...............",
        ".KK.KpppKKKKKKKK...............",
        ".KppppKKKKKRRRRKKKKK...KKKKK...",
        ".KpppKKKKKRRRKppppKKKKpppKK....",
        "..KKKKKKKKKKKKpppppKKppKK......",
        "....KK....KKKppppppppKKK.......",
        "....KK...KKKpppppppppppppKKKK..",
        "........KKppppppKKpppppppKKppKK",
        "........KKpppppKKKpppKKKpppKKKK",
        "........KKKKppKKKKppKhhKKpppK.K",
        ".........KKKKhhKKKhhhhhhKKppKK.",
        ".........KKKhhhKKKhhKKhhKKKppK.",
        ".......KKKKKKhKKKhhhKhhKK..K.K.",
        "..........KKKKhKKhhhKhhK.......",
        "..........KKKKhKKhhhhhhK.......",
        ".............KKahhhhhhhK.......",
        ".................KKKKKKK.......",
        ".......................K.......",
    };
}
