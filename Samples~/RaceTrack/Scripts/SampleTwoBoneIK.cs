using UnityEngine;

namespace Handyman.Samples.RaceTrack
{
    // Bends a three-joint limb (shoulder, elbow, wrist) so its end reaches a target, with the elbow turned
    // towards a hint, using the law of cosines.
    public static class SampleTwoBoneIK
    {
        public static void Solve(Transform upper, Transform middle, Transform end, Vector3 target, Vector3 hint)
        {
            Vector3 a = upper.position, b = middle.position, c = end.position;
            Vector3 ab = b - a, bc = c - b, ac = c - a, at = target - a;
            float abLength = ab.magnitude, bcLength = bc.magnitude;
            float reach = Mathf.Clamp(at.magnitude, Mathf.Abs(abLength - bcLength) + 1e-4f, abLength + bcLength - 1e-4f);

            Vector3 axis = Vector3.Cross(ab, bc);
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(ab, hint - a);
            float bend = Angle(ac.magnitude, abLength, bcLength) - Angle(reach, abLength, bcLength);
            middle.rotation = Quaternion.AngleAxis(bend * Mathf.Rad2Deg, axis.normalized) * middle.rotation;

            upper.rotation = Quaternion.FromToRotation(end.position - a, at) * upper.rotation;

            Vector3 reachLine = end.position - a;
            Vector3 elbow = Vector3.ProjectOnPlane(middle.position - a, reachLine);
            Vector3 toward = Vector3.ProjectOnPlane(hint - a, reachLine);
            if (elbow.sqrMagnitude > 1e-8f && toward.sqrMagnitude > 1e-8f)
                upper.rotation = Quaternion.FromToRotation(elbow, toward) * upper.rotation;
        }

        // The angle opposite the side of length opposite, in a triangle with the other two sides.
        static float Angle(float opposite, float side1, float side2) =>
            Mathf.Acos(Mathf.Clamp((side1 * side1 + side2 * side2 - opposite * opposite) / (2 * side1 * side2), -1, 1));
    }
}
