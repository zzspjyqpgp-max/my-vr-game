// Put this in Assets/Editor/. Wires up the official Gorilla Locomotion script for you.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AddGorillaMovement
{
    [MenuItem("Tools/Horror Setup/3. Add Gorilla Movement")]
    static void Add()
    {
        var rig = GameObject.Find("XR Origin (VR)");
        var cam = rig ? rig.GetComponentInChildren<Camera>() : null;
        var left = rig ? rig.transform.Find("Camera Offset/LeftHand") : null;
        var right = rig ? rig.transform.Find("Camera Offset/RightHand") : null;
        if (!cam || !left || !right) { Debug.LogError("Need XR Origin (VR) with a camera, LeftHand and RightHand."); return; }
        if (rig.GetComponent<GorillaLocomotion.Player>()) { Debug.Log("Movement is already added."); return; }

        var body = Undo.AddComponent<Rigidbody>(rig);
        body.freezeRotation = true;
        body.collisionDetectionMode = CollisionDetectionMode.Continuous;

        cam.gameObject.layer = 2; // Ignore Raycast, so you don't push off yourself
        var head = Undo.AddComponent<SphereCollider>(cam.gameObject);
        head.radius = 0.15f;

        var torso = new GameObject("BodyCollider") { layer = 2 };
        Undo.RegisterCreatedObjectUndo(torso, "Gorilla movement");
        torso.transform.SetParent(cam.transform, false);
        var capsule = torso.AddComponent<CapsuleCollider>();
        capsule.radius = 0.15f;
        capsule.height = 0.5f;
        capsule.center = new Vector3(0, -0.3f, 0);

        var player = Undo.AddComponent<GorillaLocomotion.Player>(rig);
        player.headCollider = head;
        player.bodyCollider = capsule;
        player.leftHandTransform = left;
        player.rightHandTransform = right;
        player.leftHandFollower = Follower("LeftFollower", left);
        player.rightHandFollower = Follower("RightFollower", right);
        player.velocityHistorySize = 8;
        player.velocityLimit = 0.4f;
        player.maxJumpSpeed = 6.5f;
        player.jumpMultiplier = 1.1f;
        player.locomotionEnabledLayers = ~(1 << 2);

        EditorUtility.SetDirty(player);
        EditorSceneManager.MarkSceneDirty(rig.scene);
        Debug.Log("Gorilla movement added.");
    }

    // The visible hand ball moves here, so your hands stop at walls
    static Transform Follower(string name, Transform hand)
    {
        var follower = new GameObject(name).transform;
        Undo.RegisterCreatedObjectUndo(follower.gameObject, "Gorilla movement");
        follower.position = hand.position;
        var ball = hand.Find("Sphere");
        if (ball)
        {
            Undo.SetTransformParent(ball, follower, "Gorilla movement");
            ball.localPosition = Vector3.zero;
        }
        return follower;
    }
}
