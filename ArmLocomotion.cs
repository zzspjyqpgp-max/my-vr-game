using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace VRFacility
{
    // Move by pushing your hands on floors, walls and objects. No joystick walking.
    [RequireComponent(typeof(CharacterController))]
    public class ArmLocomotion : MonoBehaviour
    {
        [Header("Feel (tune these in the headset)")]
        public float pushStrength = 1.05f;
        public float jumpStrength = 1.2f;
        public float maxSpeed = 7f;
        public float maxArmLength = 1.3f;
        public float handRadius = 0.08f;
        public float gravity = 9.8f;
        [Header("Comfort")]
        public bool snapTurn = true;
        public float snapDegrees = 45f;

        public Transform head;
        [System.NonSerialized] public bool frozen;
        [System.NonSerialized] public float boost = 1f, reach = 1f;
        [System.NonSerialized] public bool fly;
        public Hand left, right;

        public class Hand
        {
            public XRNode node;
            public Transform visual;
            public Vector3 anchor, normal;
            public bool touching;
            public float trigger;
        }

        CharacterController body;
        Vector3 velocity, averageVelocity;
        bool wasTouching, turnReady = true, ready;
        Vector3 spawnPoint;
        const int Mask = ~(1 << 2); // everything except the player layer

        public void Init(Transform headT, Transform leftT, Transform rightT, Vector3 spawn)
        {
            head = headT;
            left = new Hand { node = XRNode.LeftHand, visual = leftT };
            right = new Hand { node = XRNode.RightHand, visual = rightT };
            spawnPoint = spawn;
            body = GetComponent<CharacterController>();
            body.radius = 0.22f;
            body.height = 0.5f;
            body.stepOffset = 0.05f;
            body.minMoveDistance = 0f;
            var subs = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subs);
            foreach (var s in subs) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            Application.onBeforeRender += TrackHead;
        }

        void OnDestroy() { Application.onBeforeRender -= TrackHead; }

        static bool Pose(XRNode node, out Vector3 p, out Quaternion r)
        {
            var d = InputDevices.GetDeviceAtXRNode(node);
            p = Vector3.zero; r = Quaternion.identity;
            return d.isValid
                && d.TryGetFeatureValue(CommonUsages.devicePosition, out p)
                && d.TryGetFeatureValue(CommonUsages.deviceRotation, out r);
        }

        void TrackHead()
        {
            if (Pose(XRNode.Head, out var p, out var r)) head.SetLocalPositionAndRotation(p, r);
        }

        public void Teleport(Vector3 headTarget)
        {
            body.enabled = false;
            transform.position += headTarget - head.position;
            body.enabled = true;
            velocity = averageVelocity = Vector3.zero;
            Release(left); Release(right);
            wasTouching = false;
        }

        public void Respawn() { Teleport(spawnPoint); }

        void Release(Hand h) { h.touching = false; h.visual.position = head.position; }

        void Update()
        {
            TrackHead();
            if (!ready)
            {
                if (head.localPosition.sqrMagnitude < 0.01f) return; // wait for headset
                body.center = head.localPosition + Vector3.down * 0.2f;
                Respawn();
                ready = true;
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 0f || frozen) return;
            body.center = head.localPosition + Vector3.down * 0.2f;

            Vector3 push = Vector3.zero;
            int count = 0;
            UpdateHand(left, ref push, ref count);
            UpdateHand(right, ref push, ref count);
            if (fly)
            {
                // Hold the right trigger to fly where you look.
                if (right.trigger > 0.2f) body.Move(head.forward * right.trigger * 4f * boost * dt);
                velocity = averageVelocity = Vector3.zero;
                wasTouching = false;
                SnapTurn();
                return;
            }
            bool touching = count > 0;
            Vector3 before = transform.position;

            if (touching)
            {
                body.Move(Vector3.ClampMagnitude(push / count * pushStrength * boost, maxSpeed * boost * dt));
                velocity = Vector3.zero;
                Vector3 now = (transform.position - before) / dt;
                averageVelocity = Vector3.Lerp(averageVelocity, now, 1f - Mathf.Exp(-18f * dt));
            }
            else
            {
                if (wasTouching) velocity = Vector3.ClampMagnitude(averageVelocity * jumpStrength, maxSpeed * boost);
                velocity += Vector3.down * gravity * dt;
                var flags = body.Move(velocity * dt);
                if ((flags & CollisionFlags.Below) != 0)
                    velocity = Vector3.MoveTowards(new Vector3(velocity.x, -0.5f, velocity.z), Vector3.down * 0.5f, 12f * dt);
                if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0) velocity.y = 0;
                averageVelocity = velocity;
            }
            wasTouching = touching;

            SnapTurn();
            if (transform.position.y < -20f) Respawn();
        }

        void UpdateHand(Hand h, ref Vector3 push, ref int count)
        {
            if (!Pose(h.node, out var p, out var r)) { h.touching = false; return; }
            var d = InputDevices.GetDeviceAtXRNode(h.node);
            d.TryGetFeatureValue(CommonUsages.trigger, out h.trigger);

            Vector3 target = transform.TransformPoint(p);
            Vector3 shoulder = head.position + Vector3.down * 0.2f;
            target = shoulder + Vector3.ClampMagnitude((target - shoulder) * reach, maxArmLength * reach);
            h.visual.rotation = transform.rotation * r;

            if (h.touching)
            {
                // Stay planted until pulled away from the surface or stretched too far.
                if (Vector3.Dot(target - h.anchor, h.normal) > 0.01f || Vector3.Distance(target, h.anchor) > 0.9f * reach)
                    h.touching = false;
            }

            if (!h.touching)
            {
                Vector3 from = h.visual.position;
                Vector3 move = target - from;
                if (move.magnitude > 0.0001f &&
                    Physics.SphereCast(from, handRadius, move.normalized, out var hit, move.magnitude, Mask, QueryTriggerInteraction.Ignore))
                {
                    h.anchor = hit.point + hit.normal * (handRadius + 0.005f);
                    h.normal = hit.normal;
                    h.touching = true;
                    d.SendHapticImpulse(0, 0.3f, 0.04f);
                }
                else h.visual.position = target;
            }

            if (h.touching)
            {
                h.visual.position = h.anchor;
                push += h.anchor - target;
                count++;
            }
        }

        void SnapTurn()
        {
            if (!snapTurn) return;
            InputDevices.GetDeviceAtXRNode(XRNode.RightHand).TryGetFeatureValue(CommonUsages.primary2DAxis, out var stick);
            if (Mathf.Abs(stick.x) < 0.3f) turnReady = true;
            else if (turnReady && Mathf.Abs(stick.x) > 0.7f)
            {
                turnReady = false;
                Vector3 keep = head.position;
                body.enabled = false;
                transform.RotateAround(keep, Vector3.up, Mathf.Sign(stick.x) * snapDegrees);
                body.enabled = true;
                Release(left); Release(right);
            }
        }
    }
}
