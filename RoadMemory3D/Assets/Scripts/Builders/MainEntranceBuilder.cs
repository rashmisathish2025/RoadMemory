using System.Collections.Generic;
using RoadMemory.Data;
using TMPro;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Grand, monumental Minecraft-inspired recreation of the VIT Vellore Main Entrance:
    /// - Left-flank 16.2m tall two-tier dressed-stone VIT Identity Monument with top square cutout,
    ///   large circular VIT emblem, "VIT UNIVERSITY" and "VELLORE INSTITUTE OF TECHNOLOGY".
    /// - Right-flank unified 5-tower hollow-crown Main Gate (up to 13.6m tall) centered on the road,
    ///   with separate Entry & Exit vehicle lanes, center & side security booths, red-and-white striped
    ///   automatic boom barriers (raised for clearance), lane stop lines, pedestal flagpole, and landscaping.
    /// - Separate 40-Year Commemorative Stone Pillar near G.D. Naidu (GDN) Block.
    /// </summary>
    public static class MainEntranceBuilder
    {
        public static readonly Vector3 BoundaryPortalPos = new Vector3(0.0f, 0f, -178.56f);
        public static readonly Vector3 BoundaryMonumentPos = new Vector3(26.5f, 0f, -183.20f);
        public static readonly Vector3 BoundaryPortalInwardDir = new Vector3(6.6f, 0f, 48.0f).normalized;

        public static void BuildAuthenticMainEntrance(
            Transform gatesParent,
            GateStructureJson mainGateData,
            RoadMasterRoot roadMaster,
            Material creamStoneMat,
            Material darkStoneMat,
            Material bronzeTrimMat,
            Material terracottaMat,
            Material glassMat,
            Material foliageMat,
            int layer,
            Material barrierRedMat = null,
            Material barrierWhiteMat = null,
            Material barrierBodyMat = null
        )
        {
            BuildIdentityMonument(gatesParent, BoundaryMonumentPos, creamStoneMat, darkStoneMat, bronzeTrimMat, foliageMat, layer);

            BuildMainGateComplex(
                gatesParent,
                BoundaryPortalPos,
                BoundaryPortalInwardDir,
                creamStoneMat,
                darkStoneMat,
                bronzeTrimMat,
                terracottaMat,
                glassMat,
                foliageMat,
                barrierRedMat ?? terracottaMat,
                barrierWhiteMat ?? creamStoneMat,
                barrierBodyMat ?? bronzeTrimMat,
                layer
            );
        }

        private static void BuildIdentityMonument(
            Transform parent,
            Vector3 pos,
            Material creamStoneMat,
            Material darkStoneMat,
            Material bronzeTrimMat,
            Material foliageMat,
            int layer
        )
        {
            var root = new GameObject("BLDG_1555145366_VIT_MainMonument") { layer = layer };
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            // Exterior right/east flank outside the boundary wall facing Tiruvalam-Katpadi Road
            root.transform.rotation = Quaternion.Euler(0f, 188f, 0f);

            // 1. Grand tiered stone plaza & restrained perimeter landscaping (20m x 5.6m, clear of road)
            CreateBlock(root.transform, "PlazaOuterCurb", new Vector3(0f, 0.28f, 0f), new Vector3(20.0f, 0.56f, 5.6f), darkStoneMat, layer);
            CreateBlock(root.transform, "PlazaStoneDeck", new Vector3(0f, 0.66f, 0f), new Vector3(19.0f, 0.28f, 4.8f), creamStoneMat, layer);
            CreateBlock(root.transform, "PlanterBedFront", new Vector3(0f, 0.90f, 1.90f), new Vector3(17.4f, 0.34f, 0.9f), foliageMat, layer);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock(root.transform, $"CornerShrub_{side}", new Vector3(side * 7.8f, 1.40f, 1.90f), new Vector3(2.0f, 0.85f, 0.85f), foliageMat, layer);
            }

            // 2. Lower Monument Block (14.8m wide x 7.6m tall x 3.8m deep)
            CreateBlock(root.transform, "LowerPlinth", new Vector3(0f, 1.12f, 0f), new Vector3(15.6f, 0.64f, 4.5f), darkStoneMat, layer);
            CreateBlock(root.transform, "LowerMonumentBody", new Vector3(0f, 5.24f, 0f), new Vector3(14.6f, 7.60f, 3.7f), creamStoneMat, layer);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock(root.transform, $"LowerPilaster_{side}", new Vector3(side * 7.1f, 5.24f, 0f), new Vector3(0.95f, 7.60f, 4.0f), creamStoneMat, layer);
            }
            CreateBlock(root.transform, "LowerGrooveBand", new Vector3(0f, 8.48f, 0f), new Vector3(15.0f, 0.22f, 3.92f), darkStoneMat, layer);
            CreateBlock(root.transform, "LowerCornice", new Vector3(0f, 9.20f, 0f), new Vector3(15.6f, 0.48f, 4.35f), darkStoneMat, layer);

            // 3. Upper Narrower Monument Tower (8.8m wide x 8.0m shaft + 3.8m hollow crown -> ~21.2m total)
            CreateBlock(root.transform, "UpperTowerShaft", new Vector3(0f, 13.44f, 0f), new Vector3(8.8f, 8.00f, 3.15f), creamStoneMat, layer);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock(root.transform, $"UpperSideTrim_{side}", new Vector3(side * 4.46f, 13.44f, 0f), new Vector3(0.32f, 8.00f, 3.35f), darkStoneMat, layer);
            }

            // 4. Signature Open Square Cutout Crown
            float frameBaseY = 17.44f;
            float frameH = 3.80f;
            float pierW = 1.75f;
            CreateBlock(root.transform, "TopFrameLeft", new Vector3(-3.525f, frameBaseY + frameH * 0.5f, 0f), new Vector3(pierW, frameH, 3.15f), creamStoneMat, layer);
            CreateBlock(root.transform, "TopFrameRight", new Vector3(3.525f, frameBaseY + frameH * 0.5f, 0f), new Vector3(pierW, frameH, 3.15f), creamStoneMat, layer);
            CreateBlock(root.transform, "TopFrameLintel", new Vector3(0f, frameBaseY + frameH + 0.68f, 0f), new Vector3(8.8f, 1.36f, 3.15f), creamStoneMat, layer);
            CreateBlock(root.transform, "TopFrameCap", new Vector3(0f, frameBaseY + frameH + 1.50f, 0f), new Vector3(9.3f, 0.30f, 3.55f), darkStoneMat, layer);
            CreateBlock(root.transform, "CutoutTrimBottom", new Vector3(0f, frameBaseY + 0.10f, 0f), new Vector3(5.3f, 0.20f, 2.95f), bronzeTrimMat, layer);
            CreateBlock(root.transform, "CutoutTrimTop", new Vector3(0f, frameBaseY + frameH - 0.10f, 0f), new Vector3(5.3f, 0.20f, 2.95f), bronzeTrimMat, layer);

            // 5. Large Circular VIT Emblem (2.55m diameter) on front & back
            BuildCircularVitEmblem(root.transform, new Vector3(0f, 15.85f, 1.62f), Quaternion.Euler(0f, 180f, 0f), darkStoneMat, bronzeTrimMat, layer, 2.55f);
            BuildCircularVitEmblem(root.transform, new Vector3(0f, 15.85f, -1.62f), Quaternion.identity, darkStoneMat, bronzeTrimMat, layer, 2.55f);

            // 6. Large, crisp dark bronze/charcoal lettering
            Color inkColor = new Color(0.10f, 0.10f, 0.11f, 1.0f);
            string upperText = "<b><size=175%>VIT</size></b>\n<size=66%>UNIVERSITY</size>";
            string lowerText = "<b>VELLORE\nINSTITUTE\nOF\nTECHNOLOGY</b>";

            CreateSignText(root.transform, "UpperText_Front", upperText, new Vector3(0f, 12.25f, 1.64f), Quaternion.Euler(0f, 180f, 0f), 7.5f, 3.6f, 10.2f, inkColor, layer);
            CreateSignText(root.transform, "LowerText_Front", lowerText, new Vector3(0f, 5.00f, 1.92f), Quaternion.Euler(0f, 180f, 0f), 12.4f, 6.2f, 9.0f, inkColor, layer);

            CreateSignText(root.transform, "UpperText_Back", upperText, new Vector3(0f, 12.25f, -1.64f), Quaternion.identity, 7.5f, 3.6f, 10.2f, inkColor, layer);
            CreateSignText(root.transform, "LowerText_Back", lowerText, new Vector3(0f, 5.00f, -1.92f), Quaternion.identity, 12.4f, 6.2f, 9.0f, inkColor, layer);
        }

        private static void BuildCircularVitEmblem(
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Material darkMedallionMat,
            Material rimMat,
            int layer,
            float diameter = 1.85f
        )
        {
            var emblem = new GameObject("VIT_CircularEmblem") { layer = layer };
            emblem.transform.SetParent(parent, false);
            emblem.transform.localPosition = localPos;
            emblem.transform.localRotation = localRot;

            var outerRim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outerRim.name = "EmblemRim";
            outerRim.layer = layer;
            outerRim.transform.SetParent(emblem.transform, false);
            outerRim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            outerRim.transform.localScale = new Vector3(diameter, 0.08f, diameter);
            if (rimMat != null) outerRim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;

            var innerDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            innerDisc.name = "EmblemDisc";
            innerDisc.layer = layer;
            innerDisc.transform.SetParent(emblem.transform, false);
            innerDisc.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            innerDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            innerDisc.transform.localScale = new Vector3(diameter * 0.84f, 0.08f, diameter * 0.84f);
            if (darkMedallionMat != null) innerDisc.GetComponent<MeshRenderer>().sharedMaterial = darkMedallionMat;

            CreateSignText(emblem.transform, "EmblemVIT", "<b>VIT</b>", new Vector3(0f, 0f, -0.11f), Quaternion.identity, diameter * 0.70f, diameter * 0.35f, diameter * 1.45f, new Color(0.96f, 0.93f, 0.86f), layer);
        }

        private static void BuildMainGateComplex(
            Transform parent,
            Vector3 pos,
            Vector3 roadDir,
            Material creamStoneMat,
            Material darkStoneMat,
            Material bronzeTrimMat,
            Material terracottaMat,
            Material glassMat,
            Material foliageMat,
            Material barrierRedMat,
            Material barrierWhiteMat,
            Material barrierBodyMat,
            int layer
        )
        {
            var gateGroup = new GameObject("MainGatePortal_EntranceComplex") { layer = layer };
            gateGroup.transform.SetParent(parent, false);
            gateGroup.transform.position = pos;
            gateGroup.transform.rotation = Quaternion.LookRotation(roadDir, Vector3.up);

            // Grand Enlarged 5-Tower Gate Complex aligned over the REAL OSM Entry (x ~ -10.1) and Exit (x ~ +9.0) roads:
            // - OuterWest (-15.5m) and InnerWest (-5.0m) frame the 10.5m West/Entry opening (x = -10.1 passes cleanly through!)
            // - CenterMedian (0m) + InnerEast (+4.2m) frame the center security island
            // - InnerEast (+4.2m) and OuterEast (+14.5m) frame the 10.3m East/Exit opening (x = +9.0 passes cleanly through!)
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_OuterWest", new Vector3(-15.5f, 0f, 0f), 13.8f, 3.0f, 2.05f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_InnerWest", new Vector3(-5.0f, 0f, 0f), 17.2f, 3.2f, 2.25f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_CenterMedian", new Vector3(0f, 0f, 0f), 16.8f, 3.0f, 2.15f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_InnerEast", new Vector3(4.2f, 0f, 0f), 17.2f, 3.2f, 2.25f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_OuterEast", new Vector3(14.5f, 0f, 0f), 13.8f, 3.0f, 2.05f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);

            // Connecting low stone & terracotta security wing between InnerWest (-5.0) and CenterMedian (0) & InnerEast (+4.2)
            CreateBlock(gateGroup.transform, "WingPlinth_Center", new Vector3(-0.4f, 0.36f, 0f), new Vector3(7.6f, 0.72f, 1.05f), darkStoneMat, layer);
            CreateBlock(gateGroup.transform, "WingGatePanel_Center", new Vector3(-0.4f, 1.85f, 0f), new Vector3(7.4f, 2.26f, 0.42f), terracottaMat, layer);
            CreateBlock(gateGroup.transform, "WingTopRail_Center", new Vector3(-0.4f, 3.08f, 0f), new Vector3(7.6f, 0.22f, 0.62f), darkStoneMat, layer);

            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "West" : "East";
                float outerX = side < 0 ? -18.2f : 17.2f;
                CreateBlock(gateGroup.transform, $"OuterPlanterCurb_{tag}", new Vector3(outerX, 0.28f, 0f), new Vector3(2.6f, 0.56f, 3.6f), darkStoneMat, layer);
                CreateBlock(gateGroup.transform, $"OuterPlanterHedge_{tag}", new Vector3(outerX, 0.80f, 0f), new Vector3(2.0f, 0.60f, 2.9f), foliageMat, layer);
            }

            // Center Security Guard Booth (between the two inner towers, clear of both OSM roads)
            BuildSecurityBooth(gateGroup.transform, "CenterSecurityBooth", new Vector3(-0.4f, 0f, 3.4f), 3.4f, 3.8f, creamStoneMat, darkStoneMat, glassMat, layer);

            // Red-and-white striped Automatic Boom Barriers aligned over the real OSM Entry (x = -10.1) & Exit (x = +9.0) lanes
            BuildStripedBoomBarrier(gateGroup.transform, "EntryBoomBarrier", new Vector3(-6.8f, 0f, -0.55f), -1f, 5.2f, 48f, barrierBodyMat, barrierRedMat, barrierWhiteMat, darkStoneMat, layer);
            BuildStripedBoomBarrier(gateGroup.transform, "ExitBoomBarrier", new Vector3(6.0f, 0f, 0.55f), 1f, 5.2f, 48f, barrierBodyMat, barrierRedMat, barrierWhiteMat, darkStoneMat, layer);

            // Clear ENTRY and EXIT lane signs mounted above each real OSM passage
            BuildLaneSign(gateGroup.transform, "EntryLaneSign", "<b>ENTRY</b>", new Vector3(-10.1f, 6.45f, 0f), foliageMat, barrierWhiteMat, layer);
            BuildLaneSign(gateGroup.transform, "ExitLaneSign", "<b>EXIT</b>", new Vector3(9.2f, 6.45f, 0f), barrierRedMat, barrierWhiteMat, layer);

            // Pedestal-mounted Flagpole behind Center bay
            CreateBlock(gateGroup.transform, "FlagpolePlinth", new Vector3(-0.4f, 0.42f, 7.2f), new Vector3(2.4f, 0.84f, 2.4f), darkStoneMat, layer);
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "EntranceFlagpole";
            pole.layer = layer;
            pole.transform.SetParent(gateGroup.transform, false);
            pole.transform.localPosition = new Vector3(-0.4f, 9.6f, 7.2f);
            pole.transform.localScale = new Vector3(0.22f, 9.2f, 0.22f);
            if (darkStoneMat != null) pole.GetComponent<MeshRenderer>().sharedMaterial = darkStoneMat;
        }

        private static void BuildStripedBoomBarrier(
            Transform parent,
            string name,
            Vector3 localPos,
            float extendDirX,
            float armLength,
            float openAngleDeg,
            Material bodyMat,
            Material redMat,
            Material whiteMat,
            Material darkMat,
            int layer
        )
        {
            var root = new GameObject(name) { layer = layer };
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            // Pedestal & motor housing
            CreateBlock(root.transform, "BarrierBase", new Vector3(0f, 0.10f, 0f), new Vector3(0.75f, 0.20f, 0.75f), darkMat, layer);
            CreateBlock(root.transform, "MotorCabinet", new Vector3(0f, 0.72f, 0f), new Vector3(0.54f, 1.05f, 0.54f), bodyMat, layer);
            CreateBlock(root.transform, "CabinetCap", new Vector3(0f, 1.30f, 0f), new Vector3(0.60f, 0.12f, 0.60f), darkMat, layer);

            // Pivot arm angled upward so vehicles have unobstructed clearance
            var pivot = new GameObject("BarrierArmPivot") { layer = layer };
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 1.06f, 0f);
            pivot.transform.localRotation = Quaternion.Euler(0f, 0f, extendDirX < 0 ? -openAngleDeg : openAngleDeg);

            int segments = 8;
            float segLen = armLength / segments;
            for (int i = 0; i < segments; i++)
            {
                float xPos = extendDirX * ((i + 0.5f) * segLen);
                Material segMat = (i % 2 == 0) ? redMat : whiteMat;
                CreateBlock(pivot.transform, $"ArmSeg_{i}", new Vector3(xPos, 0f, 0f), new Vector3(segLen * 0.98f, 0.14f, 0.12f), segMat, layer);
            }
        }

        private static void BuildSecurityBooth(
            Transform parent,
            string name,
            Vector3 localPos,
            float width,
            float depth,
            Material creamStoneMat,
            Material darkStoneMat,
            Material glassMat,
            int layer
        )
        {
            var booth = new GameObject(name) { layer = layer };
            booth.transform.SetParent(parent, false);
            booth.transform.localPosition = localPos;

            CreateBlock(booth.transform, "BoothPlinth", new Vector3(0f, 0.25f, 0f), new Vector3(width + 0.3f, 0.50f, depth + 0.3f), darkStoneMat, layer);
            CreateBlock(booth.transform, "BoothWalls", new Vector3(0f, 1.25f, 0f), new Vector3(width, 1.50f, depth), creamStoneMat, layer);
            CreateBlock(booth.transform, "BoothWindows", new Vector3(0f, 2.38f, 0f), new Vector3(width + 0.06f, 0.78f, depth + 0.06f), glassMat, layer);
            CreateBlock(booth.transform, "BoothRoof", new Vector3(0f, 2.95f, 0f), new Vector3(width + 0.55f, 0.36f, depth + 0.55f), darkStoneMat, layer);
        }

        private static void BuildHollowTopGateTower(
            Transform parent,
            string name,
            Vector3 localPos,
            float totalHeight,
            float baseWidth,
            float shaftWidth,
            Material creamStoneMat,
            Material darkStoneMat,
            Material bronzeTrimMat,
            Material glassMat,
            int layer
        )
        {
            var tower = new GameObject(name) { layer = layer };
            tower.transform.SetParent(parent, false);
            tower.transform.localPosition = localPos;

            float baseH = 3.8f;
            float crownH = 2.4f;
            float midH = Mathf.Max(2.2f, totalHeight - baseH - crownH - 0.9f);

            CreateBlock(tower.transform, "BasePlinth", new Vector3(0f, 0.24f, 0f), new Vector3(baseWidth + 0.38f, 0.48f, baseWidth + 0.38f), darkStoneMat, layer);
            CreateBlock(tower.transform, "LowerBase", new Vector3(0f, 0.48f + baseH * 0.5f, 0f), new Vector3(baseWidth, baseH, baseWidth), creamStoneMat, layer);
            CreateBlock(tower.transform, "BaseWindow", new Vector3(0f, 2.25f, 0f), new Vector3(baseWidth * 0.44f, 1.35f, baseWidth + 0.08f), glassMat, layer);
            CreateBlock(tower.transform, "BaseCornice", new Vector3(0f, 0.48f + baseH + 0.16f, 0f), new Vector3(baseWidth + 0.32f, 0.32f, baseWidth + 0.32f), darkStoneMat, layer);

            float midStartY = 0.48f + baseH + 0.32f;
            CreateBlock(tower.transform, "MidShaft", new Vector3(0f, midStartY + midH * 0.5f, 0f), new Vector3(shaftWidth, midH, shaftWidth), creamStoneMat, layer);
            CreateBlock(tower.transform, "MidNeckBand", new Vector3(0f, midStartY + midH - 0.12f, 0f), new Vector3(shaftWidth + 0.22f, 0.18f, shaftWidth + 0.22f), darkStoneMat, layer);

            float crownStartY = midStartY + midH;
            float cornerW = shaftWidth * 0.26f;
            float offset = shaftWidth * 0.5f - cornerW * 0.5f;
            for (int cx = -1; cx <= 1; cx += 2)
            {
                for (int cz = -1; cz <= 1; cz += 2)
                {
                    CreateBlock(
                        tower.transform,
                        $"CrownPier_{cx}_{cz}",
                        new Vector3(cx * offset, crownStartY + crownH * 0.5f, cz * offset),
                        new Vector3(cornerW, crownH, cornerW),
                        creamStoneMat,
                        layer
                    );
                }
            }
            CreateBlock(tower.transform, "CrownSill", new Vector3(0f, crownStartY + 0.08f, 0f), new Vector3(shaftWidth * 0.85f, 0.16f, shaftWidth * 0.85f), bronzeTrimMat, layer);
            CreateBlock(tower.transform, "CrownLintel", new Vector3(0f, crownStartY + crownH + 0.36f, 0f), new Vector3(shaftWidth, 0.72f, shaftWidth), creamStoneMat, layer);
            CreateBlock(tower.transform, "CrownCap", new Vector3(0f, crownStartY + crownH + 0.82f, 0f), new Vector3(shaftWidth + 0.30f, 0.20f, shaftWidth + 0.30f), darkStoneMat, layer);
        }

        public static void BuildGdnCommemorativePillar(
            Transform parent,
            Material creamStoneMat,
            Material darkStoneMat,
            Material bronzeTrimMat,
            Material navyMat,
            int layer
        )
        {
            var existing = GameObject.Find("VIT_40Year_CommemorativePillar_GDN");
            if (existing != null) Object.DestroyImmediate(existing);

            var pillarRoot = new GameObject("VIT_40Year_CommemorativePillar_GDN") { layer = layer };
            pillarRoot.transform.SetParent(parent, false);
            pillarRoot.transform.position = new Vector3(-76.0f, 0f, -34.0f);

            CreateBlock(pillarRoot.transform, "PlazaBase", new Vector3(0f, 0.22f, 0f), new Vector3(5.4f, 0.44f, 5.4f), darkStoneMat, layer);
            CreateBlock(pillarRoot.transform, "PedestalStep", new Vector3(0f, 0.72f, 0f), new Vector3(3.2f, 0.56f, 3.2f), darkStoneMat, layer);
            CreateBlock(pillarRoot.transform, "ObeliskShaft", new Vector3(0f, 3.4f, 0f), new Vector3(1.5f, 4.8f, 1.5f), creamStoneMat, layer);
            CreateBlock(pillarRoot.transform, "ObeliskCollar", new Vector3(0f, 5.95f, 0f), new Vector3(1.8f, 0.35f, 1.8f), navyMat, layer);
            CreateBlock(pillarRoot.transform, "ObeliskCap", new Vector3(0f, 6.42f, 0f), new Vector3(1.1f, 0.6f, 1.1f), bronzeTrimMat, layer);

            string text = "<b><size=130%>40 YEARS OF VIT</size></b>\n<size=75%>COMMEMORATIVE PILLAR</size>";
            CreateSignText(pillarRoot.transform, "PillarPlaque_S", text, new Vector3(0f, 2.4f, -0.78f), Quaternion.identity, 2.8f, 1.0f, 2.6f, new Color(0.14f, 0.13f, 0.12f), layer);
            CreateSignText(pillarRoot.transform, "PillarPlaque_N", text, new Vector3(0f, 2.4f, 0.78f), Quaternion.Euler(0f, 180f, 0f), 2.8f, 1.0f, 2.6f, new Color(0.14f, 0.13f, 0.12f), layer);
        }

        private static void BuildLaneSign(
            Transform parent,
            string name,
            string label,
            Vector3 localPos,
            Material bgMat,
            Material frameMat,
            int layer
        )
        {
            var sign = new GameObject(name) { layer = layer };
            sign.transform.SetParent(parent, false);
            sign.transform.localPosition = localPos;

            CreateBlock(sign.transform, "SignFrame", new Vector3(0f, 0f, 0f), new Vector3(2.9f, 0.92f, 0.24f), frameMat, layer);
            CreateBlock(sign.transform, "SignPanel", new Vector3(0f, 0f, 0f), new Vector3(2.74f, 0.78f, 0.28f), bgMat, layer);
            CreateSignText(sign.transform, "TextFront", label, new Vector3(0f, 0f, -0.16f), Quaternion.identity, 2.5f, 0.7f, 4.5f, Color.white, layer);
            CreateSignText(sign.transform, "TextBack", label, new Vector3(0f, 0f, 0.16f), Quaternion.Euler(0f, 180f, 0f), 2.5f, 0.7f, 4.5f, Color.white, layer);
        }

        public static void BuildMainGateEntryExitRoads(
            Transform roadsParent,
            Transform intersectionsParent,
            RoadMasterRoot roadMaster,
            Material asphaltMat,
            Material kerbMat,
            Material whiteLineMat,
            int roadsLayer
        )
        {
            if (roadsParent == null) return;

            // Remove ONLY the 4 merged/U-loop entrance segments and any prior Entry/Exit replacements
            string[] obsoleteRoadIds =
            {
                "SEG_1040878740_14093702431_0",
                "SEG_14093702431_14093702455_0",
                "SEG_14093702431_14093702449_0",
                "SEG_14093702449_14093702431_0",
                "Road_MainGate_ENTRY",
                "Road_MainGate_EXIT"
            };
            foreach (string id in obsoleteRoadIds)
            {
                Transform existing = roadsParent.Find(id);
                if (existing != null) Object.DestroyImmediate(existing.gameObject);
                GameObject stray = GameObject.Find(id);
                if (stray != null) Object.DestroyImmediate(stray);
            }

            // Remove merged intersection pad NODE_14093702431 sitting in front of the center pillar
            if (intersectionsParent != null)
            {
                string[] nodeNames = { "NODE_14093702431", "INT_14093702431", "14093702431" };
                foreach (string n in nodeNames)
                {
                    Transform t = intersectionsParent.Find(n);
                    if (t != null) Object.DestroyImmediate(t.gameObject);
                }
            }

            Vector3 portalPos = BoundaryPortalPos;
            Quaternion portalRot = Quaternion.LookRotation(BoundaryPortalInwardDir, Vector3.up);

            Vector3 entryGateSouth = portalPos + portalRot * new Vector3(-3.9f, 0f, -4.2f);
            Vector3 entryGateMid   = portalPos + portalRot * new Vector3(-3.9f, 0f, 0f);
            Vector3 entryGateNorth = portalPos + portalRot * new Vector3(-3.9f, 0f, 5.5f);

            Vector3 exitGateNorth  = portalPos + portalRot * new Vector3(3.9f, 0f, 5.5f);
            Vector3 exitGateMid    = portalPos + portalRot * new Vector3(3.9f, 0f, 0f);
            Vector3 exitGateSouth  = portalPos + portalRot * new Vector3(3.9f, 0f, -4.2f);

            // ROAD 1 — ENTRY: Tiruvalam-Katpadi (-10.8, -186.6) -> Boundary Entry Gate -> Campus Fork (1.6, -146.4)
            var entryPts = BuildSmoothCurve(
                new Vector3(-10.8f, 0f, -186.6f),
                new Vector3(-7.6f, 0f, -184.0f),
                entryGateSouth,
                entryGateMid
            );
            var entryNorthPts = BuildSmoothCurve(
                entryGateMid,
                entryGateNorth,
                new Vector3(-1.8f, 0f, -156.0f),
                new Vector3(1.6f, 0f, -146.4f)
            );
            entryPts.AddRange(entryNorthPts.GetRange(1, entryNorthPts.Count - 1));

            // ROAD 2 — EXIT: Campus Fork (1.6, -146.4) -> Boundary Exit Gate -> Tiruvalam-Katpadi (8.7, -189.2)
            var exitPts = BuildSmoothCurve(
                new Vector3(1.6f, 0f, -146.4f),
                new Vector3(3.8f, 0f, -156.0f),
                exitGateNorth,
                exitGateMid
            );
            var exitSouthPts = BuildSmoothCurve(
                exitGateMid,
                exitGateSouth,
                new Vector3(6.8f, 0f, -185.0f),
                new Vector3(8.7f, 0f, -189.2f)
            );
            exitPts.AddRange(exitSouthPts.GetRange(1, exitSouthPts.Count - 1));

            var entrySeg = new RoadSegmentJson
            {
                road_segment_id = "Road_MainGate_ENTRY",
                name = "VIT Main Gate Entry Road",
                road_type = "service",
                road_category = "main_road",
                oneway = true,
                attributes = new RoadAttributesData { width = "3.8" },
                waypoints = ToWaypoints(entryPts)
            };

            var exitSeg = new RoadSegmentJson
            {
                road_segment_id = "Road_MainGate_EXIT",
                name = "VIT Main Gate Exit Road",
                road_type = "service",
                road_category = "main_road",
                oneway = true,
                attributes = new RoadAttributesData { width = "3.8" },
                waypoints = ToWaypoints(exitPts)
            };

            GameObject entryGo = RoadMeshBuilder.CreateRoadObject(entrySeg, roadsParent, asphaltMat, kerbMat, roadsLayer);
            GameObject exitGo = RoadMeshBuilder.CreateRoadObject(exitSeg, roadsParent, asphaltMat, kerbMat, roadsLayer);

            // Smooth flush asphalt junction aprons at Tiruvalam-Katpadi Road (south) and Campus Fork (north)
            // so there are zero triangular gaps or kerb overlaps
            CreateJunctionApron(
                roadsParent,
                "MainGate_ExternalJunctionApron",
                new Vector3(-11.5f, 0.054f, -187.2f),
                new Vector3(9.5f, 0.054f, -189.8f),
                new Vector3(-10.2f, 0.054f, -183.0f),
                new Vector3(8.2f, 0.054f, -184.5f),
                asphaltMat,
                roadsLayer
            );
            CreateJunctionApron(
                roadsParent,
                "MainGate_InternalForkApron",
                new Vector3(-4.2f, 0.052f, -146.2f),
                new Vector3(7.4f, 0.052f, -146.2f),
                new Vector3(-2.6f, 0.052f, -151.0f),
                new Vector3(5.8f, 0.052f, -151.0f),
                asphaltMat,
                roadsLayer
            );

            // Add crisp white stop lines & directional arrows on both lanes
            if (entryGo != null)
            {
                AddStopLineAndArrows(entryGo.transform, entryGateMid, portalRot, -2.4f, true, whiteLineMat, roadsLayer);
            }
            if (exitGo != null)
            {
                AddStopLineAndArrows(exitGo.transform, exitGateMid, portalRot, 2.4f, false, whiteLineMat, roadsLayer);
            }
        }

        private static List<Vector3> BuildSmoothCurve(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int steps = 6)
        {
            var pts = new List<Vector3>(steps + 1);
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float u = 1f - t;
                Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                pts.Add(p);
            }
            return pts;
        }

        private static WaypointData[] ToWaypoints(List<Vector3> pts)
        {
            var arr = new WaypointData[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                arr[i] = Wp(pts[i].x, pts[i].z);
            }
            return arr;
        }

        private static void CreateJunctionApron(
            Transform parent,
            string name,
            Vector3 sw,
            Vector3 se,
            Vector3 nw,
            Vector3 ne,
            Material mat,
            int layer
        )
        {
            Transform old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            var mesh = new Mesh
            {
                name = name,
                vertices = new[] { sw, nw, ne, se },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddStopLineAndArrows(
            Transform roadParent,
            Vector3 gateCenter,
            Quaternion portalRot,
            float stopOffsetZ,
            bool isEntryNorthbound,
            Material whiteMat,
            int layer
        )
        {
            float y = 0.055f;
            Vector3 stopPos = gateCenter + portalRot * new Vector3(0f, y, stopOffsetZ);
            var stopLine = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stopLine.name = "StopLine";
            stopLine.layer = layer;
            stopLine.transform.SetParent(roadParent, false);
            stopLine.transform.position = stopPos;
            stopLine.transform.rotation = portalRot;
            stopLine.transform.localScale = new Vector3(2.8f, 0.015f, 0.36f);
            if (whiteMat != null) stopLine.GetComponent<MeshRenderer>().sharedMaterial = whiteMat;
            Object.DestroyImmediate(stopLine.GetComponent<Collider>());

            float dirSign = isEntryNorthbound ? 1f : -1f;
            float[] arrowZOffsets = { -8.5f, 5.5f };
            foreach (float zOff in arrowZOffsets)
            {
                Vector3 arrowPos = gateCenter + portalRot * new Vector3(0f, y, zOff);
                var arrow = new GameObject($"DirectionArrow_{zOff}") { layer = layer };
                arrow.transform.SetParent(roadParent, false);
                arrow.transform.position = arrowPos;
                arrow.transform.rotation = portalRot * Quaternion.Euler(0f, dirSign > 0 ? 0f : 180f, 0f);

                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shaft.layer = layer;
                shaft.transform.SetParent(arrow.transform, false);
                shaft.transform.localPosition = new Vector3(0f, 0f, -0.35f);
                shaft.transform.localScale = new Vector3(0.24f, 0.015f, 1.4f);
                if (whiteMat != null) shaft.GetComponent<MeshRenderer>().sharedMaterial = whiteMat;
                Object.DestroyImmediate(shaft.GetComponent<Collider>());

                for (int side = -1; side <= 1; side += 2)
                {
                    var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wing.layer = layer;
                    wing.transform.SetParent(arrow.transform, false);
                    wing.transform.localPosition = new Vector3(side * 0.28f, 0f, 0.35f);
                    wing.transform.localRotation = Quaternion.Euler(0f, side * 38f, 0f);
                    wing.transform.localScale = new Vector3(0.22f, 0.015f, 0.85f);
                    if (whiteMat != null) wing.GetComponent<MeshRenderer>().sharedMaterial = whiteMat;
                    Object.DestroyImmediate(wing.GetComponent<Collider>());
                }
            }
        }

        public static void BuildGate1A(
            Transform gatesParent,
            RoadMasterRoot roadMaster,
            Material creamStoneMat,
            Material darkStoneMat,
            Material bronzeTrimMat,
            Material glassMat,
            Material barrierRedMat,
            Material barrierWhiteMat,
            Material barrierBodyMat,
            int layer
        )
        {
            var existing = GameObject.Find("VIT_Gate_1A");
            if (existing != null) Object.DestroyImmediate(existing);

            // Verified intersection of Chandra Avenue (SEG_10219868321_10219868335_0) with South Campus Boundary
            Vector3 gate1APos = new Vector3(-64.5f, 0f, -176.3f);
            Vector3 roadDir = InfrastructureBuilder.ResolveRoadDirectionAtPoint(
                roadMaster,
                "SEG_10219868321_10219868335_0",
                gate1APos
            );

            var root = new GameObject("VIT_Gate_1A") { layer = layer };
            root.transform.SetParent(gatesParent, false);
            root.transform.position = gate1APos;
            root.transform.rotation = Quaternion.LookRotation(roadDir, Vector3.up);

            // Distinct secondary gate: two sturdy white-marble & dark-granite pillars (7.4m tall) with 6.4m clear road opening
            float halfSpan = 4.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "West" : "East";
                float px = side * halfSpan;
                CreateBlock(root.transform, $"Gate1A_Plinth_{tag}", new Vector3(px, 0.30f, 0f), new Vector3(1.85f, 0.60f, 1.85f), darkStoneMat, layer);
                CreateBlock(root.transform, $"Gate1A_Shaft_{tag}", new Vector3(px, 3.60f, 0f), new Vector3(1.40f, 6.00f, 1.40f), creamStoneMat, layer);
                CreateBlock(root.transform, $"Gate1A_Band_{tag}", new Vector3(px, 5.40f, 0f), new Vector3(1.55f, 0.25f, 1.55f), bronzeTrimMat, layer);
                CreateBlock(root.transform, $"Gate1A_Cap_{tag}", new Vector3(px, 6.85f, 0f), new Vector3(1.80f, 0.50f, 1.80f), darkStoneMat, layer);
            }

            // Overhead signboard beam ("GATE 1A")
            CreateBlock(root.transform, "Gate1A_Beam", new Vector3(0f, 6.10f, 0f), new Vector3(9.6f, 0.85f, 1.10f), darkStoneMat, layer);
            CreateBlock(root.transform, "Gate1A_SignPlate", new Vector3(0f, 6.10f, 0f), new Vector3(5.6f, 1.05f, 1.18f), bronzeTrimMat, layer);
            CreateSignText(root.transform, "Gate1A_TextFront", "<b>GATE 1A</b>", new Vector3(0f, 6.10f, -0.62f), Quaternion.identity, 5.0f, 0.9f, 5.2f, Color.white, layer);
            CreateSignText(root.transform, "Gate1A_TextBack", "<b>GATE 1A</b>", new Vector3(0f, 6.10f, 0.62f), Quaternion.Euler(0f, 180f, 0f), 5.0f, 0.9f, 5.2f, Color.white, layer);

            // Side security cabin + raised red-and-white boom barrier
            BuildSecurityBooth(root.transform, "Gate1A_SecurityBooth", new Vector3(-6.4f, 0f, 1.6f), 2.2f, 2.4f, creamStoneMat, darkStoneMat, glassMat, layer);
            BuildStripedBoomBarrier(root.transform, "Gate1A_BoomBarrier", new Vector3(-3.0f, 0f, -0.4f), 1f, 4.4f, 48f, barrierBodyMat, barrierRedMat, barrierWhiteMat, darkStoneMat, layer);
        }

        public static void BuildCampusBoundaryWallsAndTerrain(
            CampusBoundaryRoot boundaryRoot,
            Material wallMat,
            Material trimMat,
            Material interiorGrassMat,
            Material exteriorGroundMat,
            int buildingsLayer,
            int groundLayer
        )
        {
            if (boundaryRoot == null) return;

            var oldWalls = GameObject.Find("CampusBoundaryWalls");
            if (oldWalls != null) Object.DestroyImmediate(oldWalls);
            var wallsParent = new GameObject("CampusBoundaryWalls") { layer = buildingsLayer };

            // 1. Build continuous stone/concrete perimeter walls along all verified segments
            if (boundaryRoot.wall_segments != null)
            {
                foreach (var seg in boundaryRoot.wall_segments)
                {
                    if (seg.points == null || seg.points.Length < 2) continue;
                    var segRoot = new GameObject(seg.wall_id) { layer = buildingsLayer };
                    segRoot.transform.SetParent(wallsParent.transform, false);

                    for (int i = 0; i < seg.points.Length - 1; i++)
                    {
                        Vector3 a = new Vector3(seg.points[i].x_m, 0f, seg.points[i].z_m);
                        Vector3 b = new Vector3(seg.points[i + 1].x_m, 0f, seg.points[i + 1].z_m);
                        float len = Vector3.Distance(a, b);
                        if (len < 0.4f) continue;

                        Vector3 mid = 0.5f * (a + b);
                        Vector3 dir = (b - a).normalized;

                        var span = new GameObject($"Span_{i}") { layer = buildingsLayer };
                        span.transform.SetParent(segRoot.transform, false);
                        span.transform.position = mid;
                        span.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                        // Dark granite plinth + stone/concrete wall + top coping cap
                        CreateBlock(span.transform, "WallPlinth", new Vector3(0f, 0.22f, 0f), new Vector3(0.82f, 0.44f, len + 0.2f), trimMat, buildingsLayer);
                        CreateBlock(span.transform, "WallBody", new Vector3(0f, 1.52f, 0f), new Vector3(0.62f, 2.16f, len), wallMat, buildingsLayer);
                        CreateBlock(span.transform, "WallCap", new Vector3(0f, 2.70f, 0f), new Vector3(0.80f, 0.22f, len + 0.18f), trimMat, buildingsLayer);

                        // Intermediate pilasters every ~22m
                        int pilasters = Mathf.Max(1, Mathf.FloorToInt(len / 22f));
                        for (int p = 0; p <= pilasters; p++)
                        {
                            float t = (float)p / pilasters;
                            float zOff = Mathf.Lerp(-len * 0.5f, len * 0.5f, t);
                            CreateBlock(span.transform, $"Pilaster_{p}", new Vector3(0f, 1.55f, zOff), new Vector3(0.92f, 3.10f, 0.92f), trimMat, buildingsLayer);
                        }
                    }
                }
            }

            // 2. Visually separate INSIDE campus grass from OUTSIDE terrain (with S1 & S3 open subway trenches)
            var groundParent = GameObject.Find("CampusGround");
            if (groundParent != null && exteriorGroundMat != null)
            {
                if (boundaryRoot.exterior_ground != null &&
                    boundaryRoot.exterior_ground.roof_vertices != null &&
                    boundaryRoot.exterior_ground.roof_triangles != null &&
                    boundaryRoot.exterior_ground.roof_triangles.Length >= 3)
                {
                    for (int i = groundParent.transform.childCount - 1; i >= 0; i--)
                    {
                        var child = groundParent.transform.GetChild(i);
                        if (child.name.Contains("Ground") || child.name.Contains("Plane") || child.name == "EXTERIOR_GROUND_WITH_TRENCHES")
                        {
                            Object.DestroyImmediate(child.gameObject);
                        }
                    }
                    CreateZoneMeshObject(boundaryRoot.exterior_ground, groundParent.transform, exteriorGroundMat, 0.0f, groundLayer);
                }
                else
                {
                    foreach (var mr in groundParent.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (mr.gameObject.name.Contains("Ground") || mr.gameObject.name.Contains("Plane") || mr.gameObject.name == "CampusGround")
                        {
                            mr.sharedMaterial = exteriorGroundMat;
                        }
                    }
                }
            }

            var oldInterior = GameObject.Find("CampusInteriorTurf");
            if (oldInterior != null) Object.DestroyImmediate(oldInterior);
            var interiorParent = new GameObject("CampusInteriorTurf") { layer = groundLayer };

            if (boundaryRoot.interior_polygons != null && interiorGrassMat != null)
            {
                foreach (var zone in boundaryRoot.interior_polygons)
                {
                    CreateZoneMeshObject(zone, interiorParent.transform, interiorGrassMat, 0.008f, groundLayer);
                }
            }
        }

        private static void CreateZoneMeshObject(BoundaryZoneJson zone, Transform parent, Material mat, float yElev, int layer)
        {
            if (zone == null || zone.roof_vertices == null || zone.roof_triangles == null || zone.roof_triangles.Length < 3) return;
            var zoneGo = new GameObject(zone.zone_id) { layer = layer };
            zoneGo.transform.SetParent(parent, false);

            var mesh = new Mesh
            {
                name = zone.zone_id,
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            var verts = new Vector3[zone.roof_vertices.Length];
            var uvs = new Vector2[zone.roof_vertices.Length];
            for (int i = 0; i < zone.roof_vertices.Length; i++)
            {
                float vx = zone.roof_vertices[i].x_m;
                float vz = zone.roof_vertices[i].z_m;
                verts[i] = new Vector3(vx, yElev, vz);
                uvs[i] = new Vector2(vx * 0.05f, vz * 0.05f);
            }
            int[] tris = new int[zone.roof_triangles.Length];
            for (int i = 0; i < zone.roof_triangles.Length; i += 3)
            {
                tris[i] = zone.roof_triangles[i];
                tris[i + 1] = zone.roof_triangles[i + 2];
                tris[i + 2] = zone.roof_triangles[i + 1];
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            zoneGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            zoneGo.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static WaypointData Wp(float x, float z)
        {
            return new WaypointData { x_m = x, y_m = 0f, z_m = z };
        }

        private static GameObject CreateBlock(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, int layer)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateSignText(
            Transform parent,
            string name,
            string text,
            Vector3 localPos,
            Quaternion localRot,
            float width,
            float height,
            float maxFontSize,
            Color color,
            int layer
        )
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            var tmp = go.AddComponent<TextMeshPro>();
            var fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (fontAsset != null) tmp.font = fontAsset;

            tmp.rectTransform.sizeDelta = new Vector2(width, height);
            tmp.text = text;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 1.0f;
            tmp.fontSizeMax = maxFontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
        }
    }
}
