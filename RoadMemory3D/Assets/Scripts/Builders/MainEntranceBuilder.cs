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
            Vector3 monumentPos = mainGateData != null
                ? new Vector3(mainGateData.unity_x_m, 0f, mainGateData.unity_z_m)
                : new Vector3(-25.1194f, 0f, -159.0347f);

            BuildIdentityMonument(gatesParent, monumentPos, creamStoneMat, darkStoneMat, bronzeTrimMat, foliageMat, layer);

            Vector3 portalPos = new Vector3(0.6935f, 0f, -157.816f);
            Vector3 roadDir = InfrastructureBuilder.ResolveRoadDirectionAtPoint(
                roadMaster,
                "SEG_14093702431_14093702449_0",
                portalPos
            );
            BuildMainGateComplex(
                gatesParent,
                portalPos,
                roadDir,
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
            root.transform.rotation = Quaternion.Euler(0f, 165f, 0f);

            // 1. Grand tiered stone plaza & restrained perimeter landscaping
            CreateBlock(root.transform, "PlazaOuterCurb", new Vector3(0f, 0.22f, 0f), new Vector3(16.0f, 0.44f, 7.6f), darkStoneMat, layer);
            CreateBlock(root.transform, "PlazaStoneDeck", new Vector3(0f, 0.52f, 0f), new Vector3(15.2f, 0.22f, 6.8f), creamStoneMat, layer);
            CreateBlock(root.transform, "PlanterBedFront", new Vector3(0f, 0.72f, 2.55f), new Vector3(13.8f, 0.26f, 1.3f), foliageMat, layer);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock(root.transform, $"CornerShrub_{side}", new Vector3(side * 6.2f, 1.12f, 2.55f), new Vector3(1.8f, 0.70f, 1.15f), foliageMat, layer);
            }

            // 2. Lower Monument Block (11.2m wide x 5.8m tall x 3.0m deep)
            CreateBlock(root.transform, "LowerPlinth", new Vector3(0f, 0.88f, 0f), new Vector3(11.8f, 0.50f, 3.6f), darkStoneMat, layer);
            CreateBlock(root.transform, "LowerMonumentBody", new Vector3(0f, 4.03f, 0f), new Vector3(11.0f, 5.80f, 2.9f), creamStoneMat, layer);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock(root.transform, $"LowerPilaster_{side}", new Vector3(side * 5.35f, 4.03f, 0f), new Vector3(0.70f, 5.80f, 3.15f), creamStoneMat, layer);
            }
            CreateBlock(root.transform, "LowerGrooveBand", new Vector3(0f, 6.50f, 0f), new Vector3(11.3f, 0.16f, 3.10f), darkStoneMat, layer);
            CreateBlock(root.transform, "LowerCornice", new Vector3(0f, 7.05f, 0f), new Vector3(11.8f, 0.38f, 3.45f), darkStoneMat, layer);

            // 3. Upper Narrower Monument Tower (6.6m wide x 6.0m tall shaft + 3.1m hollow crown -> ~16.2m total)
            CreateBlock(root.transform, "UpperTowerShaft", new Vector3(0f, 10.24f, 0f), new Vector3(6.6f, 6.00f, 2.45f), creamStoneMat, layer);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock(root.transform, $"UpperSideTrim_{side}", new Vector3(side * 3.34f, 10.24f, 0f), new Vector3(0.24f, 6.00f, 2.60f), darkStoneMat, layer);
            }

            // 4. Signature Open Square Cutout Crown
            float frameBaseY = 13.24f;
            float frameH = 2.95f;
            float pierW = 1.35f;
            CreateBlock(root.transform, "TopFrameLeft", new Vector3(-2.625f, frameBaseY + frameH * 0.5f, 0f), new Vector3(pierW, frameH, 2.45f), creamStoneMat, layer);
            CreateBlock(root.transform, "TopFrameRight", new Vector3(2.625f, frameBaseY + frameH * 0.5f, 0f), new Vector3(pierW, frameH, 2.45f), creamStoneMat, layer);
            CreateBlock(root.transform, "TopFrameLintel", new Vector3(0f, frameBaseY + frameH + 0.52f, 0f), new Vector3(6.6f, 1.04f, 2.45f), creamStoneMat, layer);
            CreateBlock(root.transform, "TopFrameCap", new Vector3(0f, frameBaseY + frameH + 1.16f, 0f), new Vector3(7.0f, 0.24f, 2.75f), darkStoneMat, layer);
            CreateBlock(root.transform, "CutoutTrimBottom", new Vector3(0f, frameBaseY + 0.08f, 0f), new Vector3(3.9f, 0.16f, 2.30f), bronzeTrimMat, layer);
            CreateBlock(root.transform, "CutoutTrimTop", new Vector3(0f, frameBaseY + frameH - 0.08f, 0f), new Vector3(3.9f, 0.16f, 2.30f), bronzeTrimMat, layer);

            // 5. Large Circular VIT Emblem (1.85m diameter) on front & back
            BuildCircularVitEmblem(root.transform, new Vector3(0f, 12.05f, 1.26f), Quaternion.Euler(0f, 180f, 0f), darkStoneMat, bronzeTrimMat, layer);
            BuildCircularVitEmblem(root.transform, new Vector3(0f, 12.05f, -1.26f), Quaternion.identity, darkStoneMat, bronzeTrimMat, layer);

            // 6. Large, crisp dark bronze/charcoal lettering
            Color inkColor = new Color(0.11f, 0.10f, 0.09f, 1.0f);
            string upperText = "<b><size=175%>VIT</size></b>\n<size=66%>UNIVERSITY</size>";
            string lowerText = "<b>VELLORE\nINSTITUTE\nOF\nTECHNOLOGY</b>";

            CreateSignText(root.transform, "UpperText_Front", upperText, new Vector3(0f, 9.45f, 1.27f), Quaternion.Euler(0f, 180f, 0f), 5.6f, 2.8f, 7.6f, inkColor, layer);
            CreateSignText(root.transform, "LowerText_Front", lowerText, new Vector3(0f, 3.85f, 1.50f), Quaternion.Euler(0f, 180f, 0f), 9.4f, 4.8f, 6.8f, inkColor, layer);

            CreateSignText(root.transform, "UpperText_Back", upperText, new Vector3(0f, 9.45f, -1.27f), Quaternion.identity, 5.6f, 2.8f, 7.6f, inkColor, layer);
            CreateSignText(root.transform, "LowerText_Back", lowerText, new Vector3(0f, 3.85f, -1.50f), Quaternion.identity, 9.4f, 4.8f, 6.8f, inkColor, layer);
        }

        private static void BuildCircularVitEmblem(
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Material darkMedallionMat,
            Material rimMat,
            int layer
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
            outerRim.transform.localScale = new Vector3(1.85f, 0.06f, 1.85f);
            if (rimMat != null) outerRim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;

            var innerDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            innerDisc.name = "EmblemDisc";
            innerDisc.layer = layer;
            innerDisc.transform.SetParent(emblem.transform, false);
            innerDisc.transform.localPosition = new Vector3(0f, 0f, -0.04f);
            innerDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            innerDisc.transform.localScale = new Vector3(1.56f, 0.06f, 1.56f);
            if (darkMedallionMat != null) innerDisc.GetComponent<MeshRenderer>().sharedMaterial = darkMedallionMat;

            CreateSignText(emblem.transform, "EmblemVIT", "<b>VIT</b>", new Vector3(0f, 0f, -0.09f), Quaternion.identity, 1.30f, 0.65f, 2.6f, new Color(0.96f, 0.93f, 0.86f), layer);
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

            // Unified 5-Tower Gate Complex centered on the entrance road (x = 0):
            // - Center Median Tower at x = 0 (divides Entry lane [-6.8 .. -1.4] and Exit lane [+1.4 .. +6.8])
            // - Inner Flanking Towers at x = -7.2m and +7.2m (13.6m tall)
            // - Outer Wing Towers at x = -14.4m and +14.4m (10.8m tall)
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_CenterMedian", new Vector3(0f, 0f, 0f), 13.0f, 2.6f, 1.80f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_InnerWest", new Vector3(-7.2f, 0f, 0f), 13.6f, 3.0f, 2.05f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_InnerEast", new Vector3(7.2f, 0f, 0f), 13.6f, 3.0f, 2.05f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_OuterWest", new Vector3(-14.4f, 0f, 0f), 10.8f, 2.6f, 1.75f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);
            BuildHollowTopGateTower(gateGroup.transform, "GateTower_OuterEast", new Vector3(14.4f, 0f, 0f), 10.8f, 2.6f, 1.75f, creamStoneMat, darkStoneMat, bronzeTrimMat, glassMat, layer);

            // Connecting low stone & terracotta security wings + outer landscaping
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "West" : "East";
                float midX = side * 10.8f;
                CreateBlock(gateGroup.transform, $"WingPlinth_{tag}", new Vector3(midX, 0.30f, 0f), new Vector3(4.6f, 0.60f, 0.85f), darkStoneMat, layer);
                CreateBlock(gateGroup.transform, $"WingGatePanel_{tag}", new Vector3(midX, 1.55f, 0f), new Vector3(4.4f, 1.90f, 0.34f), terracottaMat, layer);
                CreateBlock(gateGroup.transform, $"WingTopRail_{tag}", new Vector3(midX, 2.58f, 0f), new Vector3(4.6f, 0.18f, 0.50f), darkStoneMat, layer);

                CreateBlock(gateGroup.transform, $"OuterPlanterCurb_{tag}", new Vector3(side * 17.2f, 0.24f, 0f), new Vector3(2.8f, 0.48f, 3.4f), darkStoneMat, layer);
                CreateBlock(gateGroup.transform, $"OuterPlanterHedge_{tag}", new Vector3(side * 17.2f, 0.70f, 0f), new Vector3(2.1f, 0.50f, 2.7f), foliageMat, layer);
            }

            // Center Median Security Guard Booth (between Entry & Exit lanes)
            BuildSecurityBooth(gateGroup.transform, "CenterSecurityBooth", new Vector3(0f, 0f, 3.0f), 2.3f, 3.6f, creamStoneMat, darkStoneMat, glassMat, layer);
            // West Side Security Checkpoint Booth
            BuildSecurityBooth(gateGroup.transform, "WestSecurityBooth", new Vector3(-10.8f, 0f, 2.8f), 3.4f, 2.8f, creamStoneMat, darkStoneMat, glassMat, layer);

            // Red-and-white striped Automatic Boom Barriers across Entry (left) & Exit (right) lanes (angled open at 48 deg)
            BuildStripedBoomBarrier(gateGroup.transform, "EntryBoomBarrier", new Vector3(-1.35f, 0f, -0.55f), -1f, 4.4f, 48f, barrierBodyMat, barrierRedMat, barrierWhiteMat, darkStoneMat, layer);
            BuildStripedBoomBarrier(gateGroup.transform, "ExitBoomBarrier", new Vector3(1.35f, 0f, 0.55f), 1f, 4.4f, 48f, barrierBodyMat, barrierRedMat, barrierWhiteMat, darkStoneMat, layer);

            // Lane Stop Lines & Center Median Curb (flush at y = 0.03f so vehicles pass smoothly)
            CreateBlock(gateGroup.transform, "EntryStopLine", new Vector3(-3.6f, 0.025f, -2.2f), new Vector3(4.2f, 0.03f, 0.42f), barrierWhiteMat, layer);
            CreateBlock(gateGroup.transform, "ExitStopLine", new Vector3(3.6f, 0.025f, 2.2f), new Vector3(4.2f, 0.03f, 0.42f), barrierWhiteMat, layer);
            CreateBlock(gateGroup.transform, "MedianDividerCurb", new Vector3(0f, 0.14f, 0.5f), new Vector3(1.6f, 0.28f, 8.2f), darkStoneMat, layer);

            // Pedestal-mounted Flagpole behind West wing
            CreateBlock(gateGroup.transform, "FlagpolePlinth", new Vector3(-10.8f, 0.35f, 6.2f), new Vector3(2.0f, 0.70f, 2.0f), darkStoneMat, layer);
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "EntranceFlagpole";
            pole.layer = layer;
            pole.transform.SetParent(gateGroup.transform, false);
            pole.transform.localPosition = new Vector3(-10.8f, 7.6f, 6.2f);
            pole.transform.localScale = new Vector3(0.18f, 7.2f, 0.18f);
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
