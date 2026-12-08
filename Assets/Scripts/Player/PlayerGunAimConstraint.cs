using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Animations.Rigging;

namespace Game.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerGunAimConstraint : RigConstraint<PlayerGunAimConstraint.AimJob,
        PlayerGunAimConstraint.AimData, PlayerGunAimConstraint.AimBinder>
    {
        [Serializable]
        public struct AimData : IAnimationJobData
        {
            [SyncSceneToStream] public Transform Cursor;
            public Transform Spine;
            public Transform UpperArm;
            public Transform Forearm;
            public Transform Hand;
            public Transform Head;

            public bool IsValid() => Cursor && Spine && UpperArm && Forearm && Hand && Head;
            public void SetDefaultValues() => this = default;
        }

        public struct AimJob : IWeightedAnimationJob
        {
            public ReadOnlyTransformHandle Cursor;
            public ReadWriteTransformHandle Spine;
            public ReadWriteTransformHandle UpperArm;
            public ReadWriteTransformHandle Forearm;
            public ReadWriteTransformHandle Hand;
            public ReadWriteTransformHandle Head;
            public FloatProperty jobWeight { get; set; }

            public void ProcessRootMotion(AnimationStream stream) { }

            public void ProcessAnimation(AnimationStream stream)
            {
                float weight = jobWeight.Get(stream);
                Vector2 cursor = Cursor.GetPosition(stream);
                Aim(stream, Spine, cursor, Vector3.up, 10f, weight);

                Vector2 shoulder = UpperArm.GetPosition(stream);
                Vector2 aim = cursor - shoulder;
                // Keep a nearby cursor from folding the forearm back through the shoulder.
                Vector2 armTarget = aim.sqrMagnitude > 0.000001f && aim.sqrMagnitude < 0.64f
                    ? shoulder + aim.normalized * 0.8f
                    : cursor;
                Aim(stream, UpperArm, armTarget, Vector3.right, 180f, weight);
                Aim(stream, Forearm, armTarget, Vector3.right, 180f, weight);
                Aim(stream, Hand, armTarget, Vector3.right, 180f, weight);
                Aim(stream, Head, cursor, Vector3.up, 45f, weight);
            }

            private static void Aim(AnimationStream stream, ReadWriteTransformHandle bone, Vector2 target,
                Vector3 localAxis, float limit, float weight)
            {
                Vector2 direction = target - (Vector2)bone.GetPosition(stream);
                if (weight <= 0f || direction.sqrMagnitude < 0.000001f)
                {
                    AnimationRuntimeUtils.PassThrough(stream, bone);
                    return;
                }

                Quaternion rotation = bone.GetRotation(stream);
                Vector2 forward = rotation * localAxis;
                float angle = Mathf.Clamp(Vector2.SignedAngle(forward, direction), -limit, limit);
                bone.SetRotation(stream, Quaternion.AngleAxis(angle * weight, Vector3.forward) * rotation);
            }
        }

        public sealed class AimBinder : AnimationJobBinder<AimJob, AimData>
        {
            public override AimJob Create(Animator animator, ref AimData data, Component component)
            {
                return new AimJob
                {
                    Cursor = ReadOnlyTransformHandle.Bind(animator, data.Cursor),
                    Spine = ReadWriteTransformHandle.Bind(animator, data.Spine),
                    UpperArm = ReadWriteTransformHandle.Bind(animator, data.UpperArm),
                    Forearm = ReadWriteTransformHandle.Bind(animator, data.Forearm),
                    Hand = ReadWriteTransformHandle.Bind(animator, data.Hand),
                    Head = ReadWriteTransformHandle.Bind(animator, data.Head)
                };
            }

            public override void Destroy(AimJob job) { }
        }
    }
}
