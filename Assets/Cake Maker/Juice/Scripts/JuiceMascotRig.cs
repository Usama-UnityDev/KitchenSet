using UnityEngine;

/// <summary>Poses the mascot's feet, arms and painted hands for the tasting sequence.</summary>
public sealed class JuiceMascotRig
{
    private readonly Transform hips, torso, head, mouth, leftFoot, rightFoot;
    private readonly Arm nearArm, farArm;
    private readonly Sprite openHand, gripHand, thumbsUp;

    public JuiceMascotRig(Transform root, Sprite[] parts, Sprite skin, Sprite gripHand, Sprite thumbsUp, int layer)
    {
        openHand = parts[4];
        this.gripHand = gripHand;
        this.thumbsUp = thumbsUp;
        leftFoot = Bone(root, "Left step", Vector2.zero);
        rightFoot = Bone(root, "Right step", Vector2.zero);
        Art(leftFoot, parts[2], new Vector2(-0.168f, 0.375f), 0.80f, layer, 120);
        Art(rightFoot, parts[3], new Vector2(0.098f, 0.375f), 0.80f, layer, 120);
        hips = Bone(root, "Hips", new Vector2(0f, 0.62f));
        torso = Bone(hips, "Spine", new Vector2(0f, -0.02f));
        Art(torso, parts[1], new Vector2(0f, 0.37f), 0.78f, layer, 123);
        head = Bone(torso, "Neck", new Vector2(0.015f, 0.71f));
        Art(head, parts[0], new Vector2(-0.11f, 0.28f), 0.74f, layer, 126);
        mouth = Bone(head, "Straw contact", new Vector2(0.126f, 0.113f));

        farArm = new Arm(torso, "Glass arm", new Vector2(0.218f, 0.47f), 0.235f, 0.235f, skin, openHand, layer, 121);
        nearArm = new Arm(torso, "Reaction arm", new Vector2(-0.21f, 0.46f), 0.265f, 0.265f, skin, openHand, layer, 122);
        Pose(0f, 0f, 0f, Vector3.zero);
    }

    public Vector3 MouthPosition => mouth.position;

    public void Walk(float cycle, float weight)
    {
        float phase = cycle * 2f * Mathf.PI;
        float stride = Mathf.Cos(phase) * weight * 0.09f;
        float lift = Mathf.Sin(phase) * weight * 0.047f;
        leftFoot.localPosition = new Vector2(stride, Mathf.Max(0f, lift));
        rightFoot.localPosition = new Vector2(-stride, Mathf.Max(0f, -lift));
        hips.localPosition = new Vector2(0f, 0.62f + Mathf.Abs(lift) * 0.45f);
    }

    public void Pose(float sip, float reaction, float nod, Vector3 glassGrip)
    {
        torso.localRotation = Quaternion.Euler(0f, 0f, 1f - sip * 17f + reaction * 5f);
        head.localRotation = Quaternion.Euler(0f, 0f, -sip * 8f + reaction * 4f - nod * 6f);

        Vector2 relaxed = new Vector2(0.29f, 0.025f + reaction * 0.015f);
        Vector2 grip = torso.InverseTransformPoint(glassGrip);
        bool grasping = sip > 0.60f;
        farArm.Reach(Vector2.Lerp(relaxed, grip, sip), 1f, grasping ? gripHand : openHand,
            17f, sip, grasping ? 141 : 124);
        Vector2 approval = new Vector2(-0.65f, 0.53f + nod * 0.018f);
        nearArm.Reach(Vector2.Lerp(new Vector2(-0.39f, 0.015f), approval, reaction), 1f,
            reaction > 0.38f ? thumbsUp : openHand, -6f, reaction, 127);
    }

    private static Transform Bone(Transform parent, string name, Vector2 position)
    {
        Transform bone = new GameObject(name).transform;
        bone.SetParent(parent, false);
        bone.localPosition = position;
        return bone;
    }

    private static SpriteRenderer Art(Transform parent, Sprite sprite, Vector2 position, float height, int layer, int order)
    {
        Transform artwork = Bone(parent, "Artwork", position);
        artwork.localScale = Vector3.one * (height / sprite.bounds.size.y);
        SpriteRenderer renderer = artwork.gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerID = layer;
        renderer.sortingOrder = order;
        return renderer;
    }

    private sealed class Arm
    {
        private readonly Transform shoulder, elbow, wrist;
        private readonly SpriteRenderer handArt;
        private readonly Sprite openHandReference;
        private readonly float upperLength, lowerLength;

        public Arm(Transform spine, string name, Vector2 origin, float upper, float lower, Sprite skin, Sprite hand, int layer, int order)
        {
            upperLength = upper;
            lowerLength = lower;
            openHandReference = hand;
            shoulder = Bone(spine, name + " shoulder", origin);
            elbow = Bone(shoulder, name + " elbow", Vector2.right * upper);
            wrist = Bone(elbow, name + " wrist", Vector2.right * lower);
            Segment(shoulder, skin, upper, 0.122f, layer, order);
            Segment(elbow, skin, lower, 0.099f, layer, order + 2);
            handArt = Art(wrist, hand, Vector2.zero, 0.105f, layer, order + 3);
        }

        public void Reach(Vector2 target, float bend, Sprite hand, float handAngle, float poseWeight, int handOrder)
        {
            Vector2 delta = target - (Vector2)shoulder.localPosition;
            Vector2 direction = delta.sqrMagnitude > 0.00001f ? delta.normalized : Vector2.down;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f, upperLength + lowerLength - 0.001f);
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float outward = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector2 upper = direction * along + new Vector2(-direction.y, direction.x) * (outward * bend);
            Vector2 lower = direction * distance - upper;
            float shoulderAngle = Mathf.Atan2(upper.y, upper.x) * Mathf.Rad2Deg;
            float forearmAngle = Mathf.Atan2(lower.y, lower.x) * Mathf.Rad2Deg;
            shoulder.localRotation = Quaternion.Euler(0f, 0f, shoulderAngle);
            elbow.localRotation = Quaternion.Euler(0f, 0f, forearmAngle - shoulderAngle);
            float wristAngle = hand == openHandReference ? Mathf.LerpAngle(forearmAngle, handAngle, poseWeight) : handAngle;
            wrist.localRotation = Quaternion.Euler(0f, 0f, wristAngle - forearmAngle);
            if (handArt.sprite != hand)
            {
                handArt.sprite = hand;
                handArt.transform.localScale = Vector3.one * (0.105f / hand.bounds.size.y);
            }
            handArt.sortingOrder = handOrder;
        }

        private static void Segment(Transform bone, Sprite sprite, float length, float width, int layer, int order)
        {
            Transform artwork = Art(bone, sprite, Vector2.right * (length * 0.5f), width, layer, order).transform;
            artwork.localScale = new Vector3((length + width * 0.72f) / sprite.bounds.size.x,
                artwork.localScale.y, 1f);
        }
    }
}
