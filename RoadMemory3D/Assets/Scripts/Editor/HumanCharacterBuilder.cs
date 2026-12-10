using UnityEngine;

namespace RoadMemory.Editor
{
    public enum HumanPoseType
    {
        Driver,
        Passenger,
        ScooterRider,
        Cyclist
    }

    public struct HumanRigRefs
    {
        public Transform Root;
        public Transform LeftHip;
        public Transform LeftKnee;
        public Transform RightHip;
        public Transform RightKnee;
    }

    public static class HumanCharacterBuilder
    {
        public static HumanRigRefs BuildHuman(
            Transform parent,
            string name,
            HumanPoseType pose,
            Vector3 seatPos,
            Color shirtColor,
            Color pantsColor,
            Color skinColor,
            bool withHelmet,
            Color helmetColor,
            bool withBackpack,
            Color backpackColor,
            Vector3? handTargetLocal = null,
            Vector3? footTargetLocal = null)
        {
            var refs = new HumanRigRefs();

            Material shirtMat = VehicleMeshPrimitives.GetMaterial($"Human_Shirt_{ColorKey(shirtColor)}", shirtColor, 0.05f, 0.25f);
            Material pantsMat = VehicleMeshPrimitives.GetMaterial($"Human_Pants_{ColorKey(pantsColor)}", pantsColor, 0.05f, 0.2f);
            Material skinMat = VehicleMeshPrimitives.GetMaterial($"Human_Skin_{ColorKey(skinColor)}", skinColor, 0.02f, 0.3f);
            Material shoeMat = VehicleMeshPrimitives.GetMaterial("Human_Shoes_Dark", new Color(0.14f, 0.14f, 0.16f), 0.1f, 0.35f);
            Material hairMat = VehicleMeshPrimitives.GetMaterial("Human_Hair_Dark", new Color(0.12f, 0.09f, 0.07f), 0.05f, 0.2f);
            Material helmetMat = VehicleMeshPrimitives.GetMaterial($"Human_Helmet_{ColorKey(helmetColor)}", helmetColor, 0.25f, 0.65f);
            Material visorMat = VehicleMeshPrimitives.GetMaterial("Human_HelmetVisor", new Color(0.08f, 0.10f, 0.14f, 0.85f), 0.2f, 0.9f, true);
            Material packMat = VehicleMeshPrimitives.GetMaterial($"Human_Pack_{ColorKey(backpackColor)}", backpackColor, 0.05f, 0.3f);

            Mesh pelvisMesh = VehicleMeshPrimitives.BuildTaperedBox("Human_Pelvis", new Vector3(0.28f, 0.14f, 0.20f), 0.95f, 0.95f);
            Mesh torsoMesh = VehicleMeshPrimitives.BuildTaperedBox("Human_Torso", new Vector3(0.32f, 0.44f, 0.20f), 1.12f, 1.05f);
            Mesh neckMesh = VehicleMeshPrimitives.BuildCylinderY("Human_Neck", 0.05f, 0.045f, 0.08f, 8);
            Mesh headMesh = VehicleMeshPrimitives.BuildTaperedBox("Human_Head", new Vector3(0.19f, 0.22f, 0.20f), 0.92f, 0.92f);
            Mesh hairMesh = VehicleMeshPrimitives.BuildTaperedBox("Human_HairCap", new Vector3(0.205f, 0.10f, 0.215f), 0.9f, 0.9f);
            Mesh helmetMesh = VehicleMeshPrimitives.BuildTaperedBox("Human_Helmet", new Vector3(0.24f, 0.19f, 0.26f), 0.82f, 0.85f);
            Mesh visorMesh = VehicleMeshPrimitives.BuildTaperedBox("Human_Visor", new Vector3(0.20f, 0.08f, 0.04f), 0.95f, 0.9f);
            Mesh packMesh = VehicleMeshPrimitives.BuildTaperedBox("Human_Backpack", new Vector3(0.26f, 0.34f, 0.14f), 0.88f, 0.85f);

            Mesh upperArmMesh = VehicleMeshPrimitives.BuildCylinderY("Human_UpperArm", 0.052f, 0.046f, 0.26f, 8);
            Mesh forearmMesh = VehicleMeshPrimitives.BuildCylinderY("Human_Forearm", 0.044f, 0.036f, 0.24f, 8);
            Mesh handMesh = VehicleMeshPrimitives.BuildTaperedBox("Human_Hand", new Vector3(0.065f, 0.08f, 0.075f), 0.85f, 0.85f);

            Mesh thighMesh = VehicleMeshPrimitives.BuildCylinderY("Human_Thigh", 0.072f, 0.058f, 0.40f, 8);
            Mesh shinMesh = VehicleMeshPrimitives.BuildCylinderY("Human_Shin", 0.056f, 0.044f, 0.40f, 8);
            Mesh shoeMesh = VehicleMeshPrimitives.BuildTaperedBox("Human_Shoe", new Vector3(0.095f, 0.07f, 0.21f), 0.85f, 0.78f);

            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = seatPos;
            refs.Root = root;

            // Pelvis at local (0, 0.07, 0)
            VehicleMeshPrimitives.CreatePart(root, "Pelvis", pelvisMesh, pantsMat, new Vector3(0f, 0.07f, 0f), Vector3.zero, Vector3.one);

            // Torso pivot at top of pelvis
            float leanDeg = pose == HumanPoseType.Cyclist ? 24f : (pose == HumanPoseType.ScooterRider ? 8f : -4f);
            var torsoPivot = new GameObject("TorsoPivot").transform;
            torsoPivot.SetParent(root, false);
            torsoPivot.localPosition = new Vector3(0f, 0.13f, 0f);
            torsoPivot.localEulerAngles = new Vector3(leanDeg, 0f, 0f);

            VehicleMeshPrimitives.CreatePart(torsoPivot, "Torso", torsoMesh, shirtMat, new Vector3(0f, 0.22f, 0f), Vector3.zero, Vector3.one);

            if (withBackpack)
            {
                VehicleMeshPrimitives.CreatePart(torsoPivot, "Backpack", packMesh, packMat, new Vector3(0f, 0.23f, -0.17f), Vector3.zero, Vector3.one);
            }

            // Head & Neck
            var headPivot = new GameObject("HeadPivot").transform;
            headPivot.SetParent(torsoPivot, false);
            headPivot.localPosition = new Vector3(0f, 0.45f, 0f);
            headPivot.localEulerAngles = new Vector3(-leanDeg * 0.7f, 0f, 0f);

            VehicleMeshPrimitives.CreatePart(headPivot, "Neck", neckMesh, skinMat, new Vector3(0f, 0.03f, 0f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(headPivot, "Head", headMesh, skinMat, new Vector3(0f, 0.16f, 0.01f), Vector3.zero, Vector3.one);

            if (withHelmet)
            {
                VehicleMeshPrimitives.CreatePart(headPivot, "Helmet", helmetMesh, helmetMat, new Vector3(0f, 0.20f, 0.0f), Vector3.zero, Vector3.one);
                if (pose == HumanPoseType.ScooterRider)
                    VehicleMeshPrimitives.CreatePart(headPivot, "Visor", visorMesh, visorMat, new Vector3(0f, 0.17f, 0.125f), Vector3.zero, Vector3.one);
            }
            else
            {
                VehicleMeshPrimitives.CreatePart(headPivot, "Hair", hairMesh, hairMat, new Vector3(0f, 0.245f, -0.005f), Vector3.zero, Vector3.one);
            }

            // Arms
            BuildArm(torsoPivot, "LeftArm", -0.19f, pose, handTargetLocal, root, shirtMat, skinMat, upperArmMesh, forearmMesh, handMesh);
            BuildArm(torsoPivot, "RightArm", 0.19f, pose, handTargetLocal, root, shirtMat, skinMat, upperArmMesh, forearmMesh, handMesh);

            // Legs
            BuildLeg(root, "LeftLeg", -0.095f, pose, footTargetLocal, pantsMat, shoeMat, thighMesh, shinMesh, shoeMesh, out refs.LeftHip, out refs.LeftKnee);
            BuildLeg(root, "RightLeg", 0.095f, pose, footTargetLocal, pantsMat, shoeMat, thighMesh, shinMesh, shoeMesh, out refs.RightHip, out refs.RightKnee);

            return refs;
        }

        private static void BuildArm(
            Transform torsoPivot,
            string name,
            float sideX,
            HumanPoseType pose,
            Vector3? handTargetInVehicle,
            Transform humanRoot,
            Material shirtMat,
            Material skinMat,
            Mesh upperArmMesh,
            Mesh forearmMesh,
            Mesh handMesh)
        {
            var shoulder = new GameObject(name + "_Shoulder").transform;
            shoulder.SetParent(torsoPivot, false);
            shoulder.localPosition = new Vector3(sideX, 0.39f, 0.01f);

            float upperX, elbowX, splayZ;
            if (pose == HumanPoseType.Passenger)
            {
                upperX = -22f;
                elbowX = -48f;
                splayZ = sideX < 0 ? 5f : -5f;
            }
            else if (pose == HumanPoseType.Cyclist)
            {
                upperX = -52f;
                elbowX = -25f;
                splayZ = sideX < 0 ? 4f : -4f;
            }
            else if (pose == HumanPoseType.ScooterRider)
            {
                upperX = -56f;
                elbowX = -30f;
                splayZ = sideX < 0 ? -4f : 4f;
            }
            else // Driver
            {
                upperX = -48f;
                elbowX = -40f;
                splayZ = sideX < 0 ? -6f : 6f;
            }

            shoulder.localEulerAngles = new Vector3(upperX, 0f, splayZ);
            VehicleMeshPrimitives.CreatePart(shoulder, "UpperArm", upperArmMesh, shirtMat, new Vector3(0f, -0.13f, 0f), Vector3.zero, Vector3.one);

            var elbow = new GameObject(name + "_Elbow").transform;
            elbow.SetParent(shoulder, false);
            elbow.localPosition = new Vector3(0f, -0.25f, 0f);
            elbow.localEulerAngles = new Vector3(elbowX, 0f, 0f);

            VehicleMeshPrimitives.CreatePart(elbow, "Forearm", forearmMesh, skinMat, new Vector3(0f, -0.12f, 0f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(elbow, "Hand", handMesh, skinMat, new Vector3(0f, -0.25f, 0.01f), Vector3.zero, Vector3.one);
        }

        private static void BuildLeg(
            Transform root,
            string name,
            float sideX,
            HumanPoseType pose,
            Vector3? footTarget,
            Material pantsMat,
            Material shoeMat,
            Mesh thighMesh,
            Mesh shinMesh,
            Mesh shoeMesh,
            out Transform hipOut,
            out Transform kneeOut)
        {
            var hip = new GameObject(name + "_Hip").transform;
            hip.SetParent(root, false);
            hip.localPosition = new Vector3(sideX, 0.05f, 0.02f);

            float thighX, kneeX;
            if (pose == HumanPoseType.ScooterRider)
            {
                thighX = -76f;
                kneeX = 78f;
            }
            else if (pose == HumanPoseType.Cyclist)
            {
                thighX = -45f;
                kneeX = 55f;
            }
            else // Driver / Passenger
            {
                thighX = -82f;
                kneeX = 82f;
            }

            hip.localEulerAngles = new Vector3(thighX, 0f, 0f);
            VehicleMeshPrimitives.CreatePart(hip, "Thigh", thighMesh, pantsMat, new Vector3(0f, -0.20f, 0f), Vector3.zero, Vector3.one);

            var knee = new GameObject(name + "_Knee").transform;
            knee.SetParent(hip, false);
            knee.localPosition = new Vector3(0f, -0.39f, 0f);
            knee.localEulerAngles = new Vector3(kneeX, 0f, 0f);

            VehicleMeshPrimitives.CreatePart(knee, "Shin", shinMesh, pantsMat, new Vector3(0f, -0.20f, 0f), Vector3.zero, Vector3.one);
            VehicleMeshPrimitives.CreatePart(knee, "Shoe", shoeMesh, shoeMat, new Vector3(0f, -0.40f, 0.05f), Vector3.zero, Vector3.one);

            hipOut = hip;
            kneeOut = knee;
        }

        private static string ColorKey(Color c)
        {
            Color32 c32 = c;
            return $"{c32.r:X2}{c32.g:X2}{c32.b:X2}";
        }
    }
}
