using UnityEngine;

// Offsets live in rider space, so rebasing the mountain never resets the orbit.
public sealed class RiderChase
{
    public float Yaw { get; private set; }
    public float Pitch { get; private set; }
    public bool Held { get; private set; }
    float radius, elevation, focusHeight;
    Vector2 previous;

    public void Begin(Vector2 point) { previous = point; Held = true; }

    public void Move(Vector2 point, float viewHeight)
    {
        if (!Held) return;
        Vector2 delta = (point - previous) / Mathf.Max(1, viewHeight);
        previous = point;
        Yaw = Mathf.DeltaAngle(0, Yaw + delta.x * 240);
        Pitch = Mathf.Clamp(Pitch - delta.y * 110, -33, 47);
    }

    public void End() { Held = false; }

    public void Reset()
    {
        End();
        Yaw = Pitch = 0;
    }

    public void Frame(Camera camera, AlpineCourse course, Vector3 support,
                      MountainEncounters.Ride ride, float saddle, float speed, float dt, bool snap)
    {
        bool sled = ride == MountainEncounters.Ride.Both;
        float blend = snap ? 1 : 1 - Mathf.Exp(-8 * dt);
        radius = Mathf.Lerp(radius, sled ? 9.7f : 7.2f + saddle * .45f, blend);
        elevation = Mathf.Lerp(elevation, sled ? 36 : 28, blend);
        focusHeight = Mathf.Lerp(focusHeight, sled ? 1.30f : .90f + saddle * .70f, blend);
        Vector3 focus = support + Vector3.up * focusHeight;
        float pitch = Mathf.Clamp(elevation + Pitch, -5, 82);
        Vector3 boom = Quaternion.Euler(pitch, Yaw, 0) * Vector3.back * radius;
        Vector3 eye = focus + boom;
        eye.y = Mathf.Max(eye.y, course.SnowHeight(eye.x, eye.z) + .78f);
        // Lead the skier in the default view. Keep the subject centred when looking back uphill.
        float lead = (.5f + .5f * Mathf.Cos(Yaw * Mathf.Deg2Rad)) * (1 - Mathf.Clamp01(Mathf.Abs(Pitch) / 45));
        Vector3 forward = Vector3.forward;
        Vector3 aim = focus + forward * (lead * (sled ? 1.7f : 2.3f));
        camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
        camera.fieldOfView = Mathf.Lerp(60, 68, Mathf.InverseLerp(9, 21, speed));
    }
}
