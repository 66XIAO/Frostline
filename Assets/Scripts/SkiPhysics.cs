using UnityEngine;

public static class SkiPhysics
{
    public enum Handling { Classic, Carve, Drift, QuickClassic }
    public static bool Direct(Handling mode)=>mode==Handling.Classic || mode==Handling.QuickClassic;
    public static float BoardHeading(Handling mode,float heading,float course,float edge,float speed,float dt,bool yeti=false)
    {
        if(mode==Handling.Classic)
            return Mathf.MoveTowardsAngle(heading,Mathf.Clamp(course+edge*32,-47,47),130*dt);
        float reach=yeti?32:41,limit=yeti?47:56;
        if(mode==Handling.QuickClassic)
            return Mathf.MoveTowardsAngle(heading,Mathf.Clamp(course+edge*reach,-limit,limit),(yeti?225:295)*dt);
        // A held edge builds an arc; releasing the edge lets the tips settle downhill.
        // Drifting turns the board across the velocity vector, carving keeps them aligned.
        bool drift=mode==Handling.Drift;
        float slip=drift?14:0;
        float edgeRate=Mathf.Clamp(speed*20,240,490)*(drift?1.65f:1);
        float pressure=Mathf.Sign(edge)*Mathf.Sqrt(Mathf.Abs(edge));
        float arc=heading+edgeRate*pressure*dt;
        arc=Mathf.LerpAngle(arc,course,1-Mathf.Exp(-(1-Mathf.Abs(edge))*(drift?1.4f:2.1f)*dt));
        return Mathf.Clamp(arc,Mathf.Max(-limit,course-reach)-slip,Mathf.Min(limit,course+reach)+slip);
    }
    public const float Step = 1f / 120f;
    public const float Gravity = 20f;
    // Interpolating height makes each centimetre of thumb travel equally useful.
    public static float JumpSpeed(float stroke)
    {
        float height = Mathf.Lerp(2.1f, 6.4f, Mathf.Clamp01(stroke));
        return Mathf.Sqrt(2f * Gravity * height);
    }
    public const float KickerSpeed = 13f;

    // Heading follows the board. Momentum approaches it at a rate limited by grip.
    public static Vector2 Slide(Vector2 velocity, float heading, float edge, float downhillGrade,
        bool braking, bool onIce, float dt, float whiteout=0,Handling mode=Handling.Classic,bool yeti=false,float turnScale=1f,float streamline=0)
    {
        float speed = velocity.magnitude;
        float direction = Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg;
        float tuck = braking ? 0 : Mathf.Clamp01(streamline);
        float grip = (onIce ? 3.0f : 12f)*(1-.15f*tuck);
        if(mode!=Handling.Classic){
            float traction=yeti?1.85f:3.2f;
            if(mode==Handling.Drift)traction*=.96f;
            grip*=traction;
        }
        float travelHeading=mode==Handling.Drift?heading-edge*14:heading;
        direction = Mathf.MoveTowardsAngle(direction, travelHeading, grip / Mathf.Max(speed, 3f) * dt * Mathf.Rad2Deg * turnScale);

        // Rolling resistance, aerodynamic drag and braking, in metres per second squared.
        float grade = Mathf.Clamp(downhillGrade, -.34f, .58f);
        float gravityAlongSlope = Gravity * grade / Mathf.Sqrt(1f + grade * grade);
        float airSpeed = speed + 8f * whiteout;
        float drag = .012f * airSpeed * airSpeed * (1-.22f*tuck) + .65f * whiteout;
        float edgeDrag = Mathf.Abs(edge) * (onIce ? .3f : .85f);
        if(mode==Handling.Drift)edgeDrag+=2.0f*Mathf.Abs(Mathf.Sin((heading-direction)*Mathf.Deg2Rad));
        float brakeDrag = braking ? (onIce ? 2.6f : 6.8f) : 0f;
        speed += (gravityAlongSlope - .35f - drag - edgeDrag - brakeDrag) * dt;
        // The downhill track advances even when the player holds the brake.
        speed = Mathf.Clamp(speed, 5f, 27f);

        float angle = direction * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * speed;
    }

    public static float LandingSpeed(float verticalSpeed, float groundRise, float dt)
    {
        // The closing speed relative to the snow, including the angle of the landing slope.
        return Mathf.Max(0f, groundRise / dt - verticalSpeed);
    }

    public static float LandingCompression(float impact)
    {
        return Mathf.Lerp(.045f, .30f, Mathf.InverseLerp(4f, 13f, impact));
    }
}
