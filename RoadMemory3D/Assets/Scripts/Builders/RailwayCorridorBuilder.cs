using System.Collections.Generic;
using RoadMemory.Data;
using RoadMemory.Runtime;
using TMPro;
using UnityEngine;

namespace RoadMemory.Builders
{
    /// <summary>
    /// Builds the complete VIT Railway Corridor:
    /// - Continuous railway tracks (ballast, sleepers, 1.676m broad-gauge rails) from East VIT through Katpadi Junction
    /// - Elevated reinforced-concrete railway bridge, structural girders, piers (clear of RUBs), abutments, parapets & barriers
    /// - Overhead electrification (OHE masts, cantilevers, contact/catenary wires)
    /// - Usable Railway Underpasses (RUBs) S1-S4 beneath the elevated bridge
    /// - Animated Indian passenger train (Electric Loco + 5 connected coaches)
    /// - Katpadi Junction Railway Station (5 verified platforms, roofs, FOB, main building, signboards) at (-1907.77, 0, 279.4)
    /// </summary>
    public static class RailwayCorridorBuilder
    {
        public const float BridgeDeckTopY = 5.40f;
        public const float BridgeSoffitY = 4.60f;
        public const float RailTopY = 5.76f;
        public const float BroadGaugeHalf = 0.84f; // ~1.68m Indian Broad Gauge
        public static readonly Vector3 KatpadiPos = new Vector3(-1907.77f, 0f, 279.40f);

        public static void BuildCompleteRailwaySystem(
            SubwaysRoot subwaysRoot,
            RoadMasterRoot roadMaster,
            Material concreteMat,
            Material darkSteelMat,
            Material ballastMat,
            Material woodSleeperMat,
            Material locoRedMat,
            Material coachBlueMat,
            Material creamMat,
            Material glassMat,
            Material yellowSignMat,
            Material exteriorPadMat,
            int subwaysLayer,
            int roadsLayer
        )
        {
            var oldRoot = GameObject.Find("RailwayInfrastructure");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            var root = new GameObject("RailwayInfrastructure") { layer = subwaysLayer };

            // Exact requested hierarchy
            var tracksParent = CreateGroup(root.transform, "RailwayTracks", subwaysLayer);
            var bridgeParent = CreateGroup(root.transform, "RailwayBridge", subwaysLayer);
            var piersParent = CreateGroup(root.transform, "BridgePiers", subwaysLayer);
            var abutmentsParent = CreateGroup(root.transform, "BridgeAbutments", subwaysLayer);
            var barriersParent = CreateGroup(root.transform, "RailwayBarriers", subwaysLayer);
            var oheParent = CreateGroup(root.transform, "OverheadElectrification", subwaysLayer);
            var underpassesParent = CreateGroup(root.transform, "RailwayUnderpasses", subwaysLayer);
            var trainModelsParent = CreateGroup(root.transform, "TrainModels", subwaysLayer);
            var trainAnimParent = CreateGroup(root.transform, "TrainAnimation", subwaysLayer);
            var stationParent = CreateGroup(root.transform, "KatpadiJunctionStation", subwaysLayer);
            var platformsParent = CreateGroup(root.transform, "Platforms", subwaysLayer);
            var signboardsParent = CreateGroup(root.transform, "StationSignboards", subwaysLayer);

            // 1. Collect RUB / Underpass exclusion zones so NO bridge pier ever blocks a subway or road
            var clearanceZones = new List<Vector3>();
            if (subwaysRoot?.underground_passages != null)
            {
                foreach (var p in subwaysRoot.underground_passages)
                {
                    if (p.waypoints == null || p.waypoints.Length == 0) continue;
                    Vector3 sum = Vector3.zero;
                    foreach (var w in p.waypoints) sum += new Vector3(w.x_m, 0f, w.z_m);
                    clearanceZones.Add(sum / p.waypoints.Length);
                }
            }

            // 2. Build continuous East->West railway alignment for both OSM tracks, extended to Katpadi Junction
            var tracks = subwaysRoot?.railway_tracks;
            var primaryTrackPts = BuildExtendedCorridorPoints(tracks != null && tracks.Length > 0 ? tracks[0] : null, 0f);
            var secondaryTrackPts = BuildExtendedCorridorPoints(tracks != null && tracks.Length > 1 ? tracks[1] : null, 5.2f);

            // Centerline between the two parallel tracks for the shared elevated concrete bridge
            var bridgeCenterPts = new List<Vector3>(primaryTrackPts.Count);
            for (int i = 0; i < primaryTrackPts.Count; i++)
            {
                Vector3 pA = primaryTrackPts[i];
                Vector3 pB = i < secondaryTrackPts.Count ? secondaryTrackPts[i] : pA + new Vector3(0f, 0f, 5.2f);
                Vector3 mid = 0.5f * (pA + pB);
                mid.y = ComputeCorridorDeckY(mid.x);
                bridgeCenterPts.Add(mid);
            }

            // Subdivide bridge centerline into ~14m steps for smooth curves, piers, and track segments
            var denseCenter = ResamplePolyline(bridgeCenterPts, 14f);
            var denseTrack1 = ResamplePolylineWithElevation(primaryTrackPts, 14f);
            var denseTrack2 = ResamplePolylineWithElevation(secondaryTrackPts, 14f);

            // 3. Build Elevated Concrete Bridge Deck, Structural Girders, Parapets, Piers, Abutments, Barriers & OHE
            BuildElevatedBridgeAndSupports(
                denseCenter,
                clearanceZones,
                bridgeParent.transform,
                piersParent.transform,
                abutmentsParent.transform,
                barriersParent.transform,
                oheParent.transform,
                concreteMat,
                darkSteelMat,
                yellowSignMat,
                subwaysLayer
            );

            // 4. Build Ballast, Sleepers & Parallel Steel Rails for both tracks
            BuildDetailedRailwayTrack(denseTrack1, "Track_1_Katpadi_Villupuram", tracksParent.transform, ballastMat, woodSleeperMat, darkSteelMat, subwaysLayer);
            BuildDetailedRailwayTrack(denseTrack2, "Track_2_Katpadi_Villupuram", tracksParent.transform, ballastMat, woodSleeperMat, darkSteelMat, subwaysLayer);

            // 5. Build Usable Railway Underpasses (RUBs) beneath the elevated bridge
            BuildRailwayUnderpasses(subwaysRoot, underpassesParent.transform, concreteMat, darkSteelMat, roadsLayer);

            // 6. Build Animated Indian Passenger Train (Electric Loco + 5 Coaches) on Track 1 above VIT campus
            BuildAndAttachIndianTrain(
                denseTrack1,
                trainModelsParent.transform,
                trainAnimParent.transform,
                locoRedMat,
                coachBlueMat,
                creamMat,
                darkSteelMat,
                glassMat,
                yellowSignMat,
                subwaysLayer
            );

            // 7. Build Katpadi Junction Railway Station (5 verified platforms) at (-1907.77, 0, 279.4)
            Vector3 westDir = (denseCenter[denseCenter.Count - 1] - denseCenter[denseCenter.Count - 2]).normalized;
            BuildKatpadiJunctionStation(
                KatpadiPos,
                westDir,
                stationParent.transform,
                platformsParent.transform,
                signboardsParent.transform,
                concreteMat,
                darkSteelMat,
                creamMat,
                locoRedMat,
                yellowSignMat,
                glassMat,
                exteriorPadMat,
                subwaysLayer
            );
        }

        private static float ComputeCorridorDeckY(float x)
        {
            // Elevated concrete bridge spans across the entire VIT campus & RUB zone (x = -350 .. 1520)
            // Smooth embankment ramp descends west of -350 down to ground level (0.15m) before Katpadi Junction (-1907.8)
            if (x >= -350f && x <= 1520f) return BridgeDeckTopY;
            if (x < -350f && x > -560f)
            {
                float t = Mathf.InverseLerp(-560f, -350f, x);
                return Mathf.Lerp(0.15f, BridgeDeckTopY, Mathf.SmoothStep(0f, 1f, t));
            }
            if (x > 1520f && x < 1720f)
            {
                float t = Mathf.InverseLerp(1720f, 1520f, x);
                return Mathf.Lerp(0.15f, BridgeDeckTopY, Mathf.SmoothStep(0f, 1f, t));
            }
            return 0.15f;
        }

        private static List<Vector3> BuildExtendedCorridorPoints(RailwayTrackJson track, float fallbackZOffset)
        {
            var pts = new List<Vector3>();
            if (track?.waypoints != null && track.waypoints.Length >= 2)
            {
                foreach (var wp in track.waypoints)
                {
                    pts.Add(new Vector3(wp.x_m, 0f, wp.z_m));
                }
                // Ensure consistent East -> West ordering
                if (pts[0].x < pts[pts.Count - 1].x)
                {
                    pts.Reverse();
                }
            }
            else
            {
                pts.Add(new Vector3(1795f, 0f, 474f + fallbackZOffset));
                pts.Add(new Vector3(-1480f, 0f, 188f + fallbackZOffset));
            }

            // Extend West end smoothly into Katpadi Junction (-1907.77, 279.4)
            Vector3 westEnd = pts[pts.Count - 1];
            Vector3 katpadiEnd = KatpadiPos + new Vector3(-140f, 0f, fallbackZOffset);
            Vector3 midWest = Vector3.Lerp(westEnd, KatpadiPos + new Vector3(0f, 0f, fallbackZOffset), 0.5f);
            pts.Add(midWest);
            pts.Add(KatpadiPos + new Vector3(0f, 0f, fallbackZOffset));
            pts.Add(katpadiEnd);
            return pts;
        }

        private static List<Vector3> ResamplePolyline(List<Vector3> src, float stepMeters)
        {
            var outPts = new List<Vector3>();
            if (src.Count < 2) return outPts;
            outPts.Add(src[0]);
            for (int i = 0; i < src.Count - 1; i++)
            {
                Vector3 a = src[i];
                Vector3 b = src[i + 1];
                float dist = Vector3.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(dist / stepMeters));
                for (int s = 1; s <= steps; s++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (float)s / steps);
                    p.y = ComputeCorridorDeckY(p.x);
                    outPts.Add(p);
                }
            }
            return outPts;
        }

        private static List<Vector3> ResamplePolylineWithElevation(List<Vector3> src, float stepMeters)
        {
            var outPts = ResamplePolyline(src, stepMeters);
            for (int i = 0; i < outPts.Count; i++)
            {
                Vector3 p = outPts[i];
                p.y = ComputeCorridorDeckY(p.x) + 0.36f; // Rail top height above deck
                outPts[i] = p;
            }
            return outPts;
        }

        private static void BuildElevatedBridgeAndSupports(
            List<Vector3> centerPts,
            List<Vector3> clearanceZones,
            Transform bridgeParent,
            Transform piersParent,
            Transform abutmentsParent,
            Transform barriersParent,
            Transform oheParent,
            Material concreteMat,
            Material steelMat,
            Material safetyYellowMat,
            int layer
        )
        {
            const float deckWidth = 11.4f;
            float distSincePier = 0f;
            float distSinceOhe = 0f;
            bool builtWestAbutment = false;
            bool builtEastAbutment = false;

            for (int i = 0; i < centerPts.Count - 1; i++)
            {
                Vector3 a = centerPts[i];
                Vector3 b = centerPts[i + 1];
                float len = Vector3.Distance(a, b);
                if (len < 0.2f) continue;

                Vector3 mid = 0.5f * (a + b);
                Vector3 fwd = (b - a).normalized;
                Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);

                bool isElevated = mid.y >= BridgeDeckTopY - 0.5f;
                bool isRamp = mid.y > 0.45f && !isElevated;

                if (isElevated || isRamp)
                {
                    // Reinforced-concrete deck slab + structural twin I-girders + side parapets
                    var span = new GameObject($"BridgeSpan_{i}") { layer = layer };
                    span.transform.SetParent(bridgeParent, false);
                    span.transform.position = mid;
                    span.transform.rotation = rot;

                    CreateBlock(span.transform, "DeckSlab", new Vector3(0f, -0.25f, 0f), new Vector3(deckWidth, 0.50f, len + 0.15f), concreteMat, layer);
                    // Structural concrete box girders under the deck
                    CreateBlock(span.transform, "GirderLeft", new Vector3(-3.2f, -0.82f, 0f), new Vector3(1.1f, 0.72f, len + 0.10f), concreteMat, layer);
                    CreateBlock(span.transform, "GirderRight", new Vector3(3.2f, -0.82f, 0f), new Vector3(1.1f, 0.72f, len + 0.10f), concreteMat, layer);

                    // Parapet walls & safety barriers on both sides
                    for (int side = -1; side <= 1; side += 2)
                    {
                        CreateBlock(span.transform, $"Parapet_{side}", new Vector3(side * (deckWidth * 0.5f - 0.22f), 0.48f, 0f), new Vector3(0.42f, 0.96f, len + 0.1f), concreteMat, layer);
                        var rail = CreateBlock(barriersParent, $"SafetyRail_{i}_{side}", Vector3.zero, new Vector3(0.10f, 0.10f, len + 0.08f), steelMat, layer);
                        rail.transform.position = mid + rot * new Vector3(side * (deckWidth * 0.5f - 0.22f), 1.12f, 0f);
                        rail.transform.rotation = rot;
                    }
                }

                // Abutments at East & West bridge ends
                if (isElevated && !builtEastAbutment)
                {
                    builtEastAbutment = true;
                    BuildAbutment(abutmentsParent, "EastBridgeAbutment", a, rot, deckWidth, concreteMat, layer);
                }
                if (!isElevated && builtEastAbutment && !builtWestAbutment && a.x < -340f)
                {
                    builtWestAbutment = true;
                    BuildAbutment(abutmentsParent, "WestBridgeAbutment", a, rot, deckWidth, concreteMat, layer);
                }

                // Supporting concrete piers every ~28m (never inside any RUB/road clearance zone)
                distSincePier += len;
                if (isElevated && distSincePier >= 28f)
                {
                    bool tooCloseToSubway = false;
                    foreach (var cz in clearanceZones)
                    {
                        if (Vector2.Distance(new Vector2(mid.x, mid.z), new Vector2(cz.x, cz.z)) < 16f)
                        {
                            tooCloseToSubway = true;
                            break;
                        }
                    }
                    if (!tooCloseToSubway)
                    {
                        distSincePier = 0f;
                        BuildBridgePier(piersParent, $"Pier_{i}", mid, rot, deckWidth, concreteMat, safetyYellowMat, layer);
                    }
                }

                // Overhead Electrification (OHE) masts & continuous contact/catenary wires every ~42m
                distSinceOhe += len;
                if (distSinceOhe >= 42f)
                {
                    distSinceOhe = 0f;
                    BuildOhePortalMast(oheParent, $"OHE_Mast_{i}", mid, rot, deckWidth, steelMat, layer);
                }

                // Continuous longitudinal contact & catenary wires above both tracks
                if (isElevated || isRamp)
                {
                    for (int tSide = -1; tSide <= 1; tSide += 2)
                    {
                        float xTrack = tSide * 2.6f;
                        var contactWire = CreateBlock(oheParent, $"OHE_ContactWire_{i}_{tSide}", Vector3.zero, new Vector3(0.05f, 0.05f, len + 0.1f), steelMat, layer);
                        contactWire.transform.position = mid + rot * new Vector3(xTrack, 5.55f, 0f);
                        contactWire.transform.rotation = rot;
                        Object.DestroyImmediate(contactWire.GetComponent<Collider>());

                        var catenaryWire = CreateBlock(oheParent, $"OHE_CatenaryWire_{i}_{tSide}", Vector3.zero, new Vector3(0.04f, 0.04f, len + 0.1f), steelMat, layer);
                        catenaryWire.transform.position = mid + rot * new Vector3(xTrack, 6.28f, 0f);
                        catenaryWire.transform.rotation = rot;
                        Object.DestroyImmediate(catenaryWire.GetComponent<Collider>());
                    }
                }
            }
        }

        private static void BuildBridgePier(Transform parent, string name, Vector3 deckPos, Quaternion rot, float deckWidth, Material concreteMat, Material yellowMat, int layer)
        {
            var pier = new GameObject(name) { layer = layer };
            pier.transform.SetParent(parent, false);
            pier.transform.position = new Vector3(deckPos.x, 0f, deckPos.z);
            pier.transform.rotation = rot;

            float colH = Mathf.Max(1.0f, deckPos.y - 1.55f);
            // Crosshead cap beam under girders
            CreateBlock(pier.transform, "PierCapBeam", new Vector3(0f, deckPos.y - 1.35f, 0f), new Vector3(deckWidth - 1.0f, 0.55f, 1.5f), concreteMat, layer);
            // Twin reinforced-concrete columns + footing
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock(pier.transform, $"PierFooting_{side}", new Vector3(side * 3.2f, 0.25f, 0f), new Vector3(1.8f, 0.50f, 1.8f), concreteMat, layer);
                CreateBlock(pier.transform, $"PierColumn_{side}", new Vector3(side * 3.2f, 0.50f + colH * 0.5f, 0f), new Vector3(1.15f, colH, 1.15f), concreteMat, layer);
                CreateBlock(pier.transform, $"PierCollar_{side}", new Vector3(side * 3.2f, 0.85f, 0f), new Vector3(1.24f, 0.25f, 1.24f), yellowMat, layer);
            }
        }

        private static void BuildAbutment(Transform parent, string name, Vector3 deckPos, Quaternion rot, float deckWidth, Material concreteMat, int layer)
        {
            var abut = new GameObject(name) { layer = layer };
            abut.transform.SetParent(parent, false);
            abut.transform.position = new Vector3(deckPos.x, 0f, deckPos.z);
            abut.transform.rotation = rot;

            CreateBlock(abut.transform, "AbutmentWall", new Vector3(0f, deckPos.y * 0.5f, 0f), new Vector3(deckWidth + 0.8f, deckPos.y, 3.2f), concreteMat, layer);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock(abut.transform, $"WingWall_{side}", new Vector3(side * (deckWidth * 0.5f + 0.4f), deckPos.y * 0.4f, 2.2f), new Vector3(0.7f, deckPos.y * 0.8f, 4.0f), concreteMat, layer);
            }
        }

        private static void BuildOhePortalMast(Transform parent, string name, Vector3 deckPos, Quaternion rot, float deckWidth, Material steelMat, int layer)
        {
            var mast = new GameObject(name) { layer = layer };
            mast.transform.SetParent(parent, false);
            mast.transform.position = deckPos;
            mast.transform.rotation = rot;

            float xMast = deckWidth * 0.5f - 0.35f;
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBlock(mast.transform, $"MastPole_{side}", new Vector3(side * xMast, 3.3f, 0f), new Vector3(0.24f, 6.6f, 0.24f), steelMat, layer);
                CreateBlock(mast.transform, $"CantileverArm_{side}", new Vector3(side * (xMast - 1.6f), 5.6f, 0f), new Vector3(3.2f, 0.14f, 0.14f), steelMat, layer);
            }
            // Cross-span portal wire beam + contact wires
            CreateBlock(mast.transform, "PortalCrossBeam", new Vector3(0f, 6.45f, 0f), new Vector3(deckWidth - 0.5f, 0.16f, 0.16f), steelMat, layer);
        }

        private static void BuildDetailedRailwayTrack(
            List<Vector3> railPts,
            string trackName,
            Transform parent,
            Material ballastMat,
            Material sleeperMat,
            Material railMat,
            int layer
        )
        {
            var trackRoot = new GameObject(trackName) { layer = layer };
            trackRoot.transform.SetParent(parent, false);

            var ballastVerts = new List<Vector3>();
            var ballastUvs = new List<Vector2>();
            var ballastTris = new List<int>();

            var railVerts = new List<Vector3>();
            var railUvs = new List<Vector2>();
            var railTris = new List<int>();

            var sleeperVerts = new List<Vector3>();
            var sleeperUvs = new List<Vector2>();
            var sleeperTris = new List<int>();

            var clipVerts = new List<Vector3>();
            var clipUvs = new List<Vector2>();
            var clipTris = new List<int>();

            for (int i = 0; i < railPts.Count - 1; i++)
            {
                Vector3 a = railPts[i];
                Vector3 b = railPts[i + 1];
                float segLen = Vector3.Distance(a, b);
                if (segLen < 0.1f) continue;

                Vector3 dir = (b - a).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;

                // 3D trapezoidal crushed-stone ballast bed (top + sloped left/right shoulders)
                Vector3 baTop = a - Vector3.up * 0.14f;
                Vector3 bbTop = b - Vector3.up * 0.14f;
                Vector3 baBot = a - Vector3.up * 0.36f;
                Vector3 bbBot = b - Vector3.up * 0.36f;

                AddQuad(ballastVerts, ballastUvs, ballastTris, baTop - right * 1.55f, bbTop - right * 1.55f, bbTop + right * 1.55f, baTop + right * 1.55f);
                AddQuad(ballastVerts, ballastUvs, ballastTris, baBot - right * 2.15f, bbBot - right * 2.15f, bbTop - right * 1.55f, baTop - right * 1.55f);
                AddQuad(ballastVerts, ballastUvs, ballastTris, baTop + right * 1.55f, bbTop + right * 1.55f, bbBot + right * 2.15f, baBot + right * 2.15f);

                // Two 3D extruded steel rails (1.68m Indian Broad Gauge, 0.11m head x 0.14m height)
                for (int rSide = -1; rSide <= 1; rSide += 2)
                {
                    Vector3 rOff = right * (rSide * BroadGaugeHalf);
                    Vector3 raTop = a + rOff;
                    Vector3 rbTop = b + rOff;
                    Vector3 raBot = raTop - Vector3.up * 0.14f;
                    Vector3 rbBot = rbTop - Vector3.up * 0.14f;

                    AddQuad(railVerts, railUvs, railTris, raTop - right * 0.055f, rbTop - right * 0.055f, rbTop + right * 0.055f, raTop + right * 0.055f);
                    AddQuad(railVerts, railUvs, railTris, raBot - right * 0.055f, rbBot - right * 0.055f, rbTop - right * 0.055f, raTop - right * 0.055f);
                    AddQuad(railVerts, railUvs, railTris, raTop + right * 0.055f, rbTop + right * 0.055f, rbBot + right * 0.055f, raBot + right * 0.055f);
                }

                // Dense prestressed concrete sleepers every ~0.95m + steel fastening clips (batched into meshes)
                int sleeperCount = Mathf.Max(1, Mathf.FloorToInt(segLen / 0.95f));
                for (int s = 0; s < sleeperCount; s++)
                {
                    float t = (s + 0.5f) / sleeperCount;
                    Vector3 sp = Vector3.Lerp(a, b, t) - Vector3.up * 0.17f;
                    AddOrientedBox(sleeperVerts, sleeperUvs, sleeperTris, sp, dir, right, 2.60f, 0.14f, 0.24f);

                    for (int rSide = -1; rSide <= 1; rSide += 2)
                    {
                        Vector3 cp = sp + right * (rSide * BroadGaugeHalf) + Vector3.up * 0.07f;
                        AddOrientedBox(clipVerts, clipUvs, clipTris, cp, dir, right, 0.24f, 0.05f, 0.28f);
                    }
                }
            }

            CreateMeshObject(trackRoot.transform, "BallastBed", ballastVerts, ballastUvs, ballastTris, ballastMat, layer);
            CreateMeshObject(trackRoot.transform, "Sleepers", sleeperVerts, sleeperUvs, sleeperTris, sleeperMat, layer);
            CreateMeshObject(trackRoot.transform, "RailClips", clipVerts, clipUvs, clipTris, railMat, layer);
            CreateMeshObject(trackRoot.transform, "SteelRails", railVerts, railUvs, railTris, railMat, layer);
        }

        private static void BuildRailwayUnderpasses(SubwaysRoot subwaysRoot, Transform parent, Material concreteMat, Material darkMat, int layer)
        {
            if (subwaysRoot?.underground_passages == null) return;
            foreach (var p in subwaysRoot.underground_passages)
            {
                if (p.waypoints == null || p.waypoints.Length < 2) continue;
                var rubGo = SubwayMeshBuilder.CreateUndergroundPassage(p, parent, concreteMat, darkMat, layer);
                if (rubGo != null)
                {
                    rubGo.name = $"{p.feature_id}_{p.name}";
                }
            }
        }

        private static void BuildAndAttachIndianTrain(
            List<Vector3> trackPts,
            Transform modelsParent,
            Transform animParent,
            Material locoRedMat,
            Material coachBlueMat,
            Material creamMat,
            Material darkSteelMat,
            Material glassMat,
            Material yellowMat,
            int layer
        )
        {
            var consist = new List<Transform>();

            // 1. Electric Locomotive (WAP-7 / Indian Railways Red-Cream-Navy)
            var loco = BuildIndianLocomotive(modelsParent, locoRedMat, creamMat, darkSteelMat, glassMat, yellowMat, layer);
            consist.Add(loco.transform);

            // 2. Five connected Indian Railways Passenger Coaches (Blue/Grey ICF/LHB livery)
            for (int c = 1; c <= 5; c++)
            {
                var coach = BuildPassengerCoach(modelsParent, $"IndianRailways_Coach_{c}", coachBlueMat, creamMat, darkSteelMat, glassMat, layer);
                consist.Add(coach.transform);
            }

            // Attach runtime simulator in TrainAnimation and place train cleanly over VIT campus bridge
            var sim = animParent.gameObject.AddComponent<IndianTrainSimulator>();
            // Start distance ~1500m from East end -> right above S3/S2 campus bridge!
            sim.Initialize(trackPts, consist, 1450f);
        }

        private static GameObject BuildIndianLocomotive(Transform parent, Material redMat, Material creamMat, Material steelMat, Material glassMat, Material yellowMat, int layer)
        {
            var loco = new GameObject("WAP7_Indian_Locomotive") { layer = layer };
            loco.transform.SetParent(parent, false);

            // Bogies & 6 broad-gauge wheels aligned to rails
            for (int b = -1; b <= 1; b += 2)
            {
                float bz = b * 5.2f;
                CreateBlock(loco.transform, $"BogieFrame_{b}", new Vector3(0f, 0.55f, bz), new Vector3(2.2f, 0.42f, 3.6f), steelMat, layer);
                for (int w = -1; w <= 1; w++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        wheel.name = $"Wheel_{b}_{w}_{side}";
                        wheel.layer = layer;
                        wheel.transform.SetParent(loco.transform, false);
                        wheel.transform.localPosition = new Vector3(side * BroadGaugeHalf, 0.42f, bz + w * 1.25f);
                        wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        wheel.transform.localScale = new Vector3(0.84f, 0.14f, 0.84f);
                        if (steelMat != null) wheel.GetComponent<MeshRenderer>().sharedMaterial = steelMat;
                    }
                }
            }

            // Underframe & cowcatcher
            CreateBlock(loco.transform, "Underframe", new Vector3(0f, 1.05f, 0f), new Vector3(2.9f, 0.45f, 17.2f), steelMat, layer);
            CreateBlock(loco.transform, "LocoBodyCream", new Vector3(0f, 2.35f, 0f), new Vector3(2.95f, 2.2f, 16.4f), creamMat, layer);
            CreateBlock(loco.transform, "LocoStripeRed", new Vector3(0f, 2.05f, 0f), new Vector3(3.00f, 0.72f, 16.45f), redMat, layer);
            CreateBlock(loco.transform, "LocoRoof", new Vector3(0f, 3.62f, 0f), new Vector3(2.6f, 0.36f, 15.8f), steelMat, layer);
            // Cab windshields + headlights
            for (int end = -1; end <= 1; end += 2)
            {
                CreateBlock(loco.transform, $"CabGlass_{end}", new Vector3(0f, 2.75f, end * 8.22f), new Vector3(2.2f, 0.65f, 0.10f), glassMat, layer);
                CreateBlock(loco.transform, $"Headlight_{end}", new Vector3(0f, 3.25f, end * 8.24f), new Vector3(0.45f, 0.35f, 0.10f), yellowMat, layer);
            }
            // Roof pantograph reaching toward OHE contact wire
            CreateBlock(loco.transform, "PantographBase", new Vector3(0f, 4.15f, -3.5f), new Vector3(1.2f, 0.7f, 1.2f), redMat, layer);
            CreateBlock(loco.transform, "PantographPan", new Vector3(0f, 4.65f, -3.5f), new Vector3(1.7f, 0.12f, 0.35f), steelMat, layer);

            return loco;
        }

        private static GameObject BuildPassengerCoach(Transform parent, string name, Material blueMat, Material creamMat, Material steelMat, Material glassMat, int layer)
        {
            var coach = new GameObject(name) { layer = layer };
            coach.transform.SetParent(parent, false);

            for (int b = -1; b <= 1; b += 2)
            {
                float bz = b * 5.8f;
                CreateBlock(coach.transform, $"Bogie_{b}", new Vector3(0f, 0.52f, bz), new Vector3(2.2f, 0.38f, 2.8f), steelMat, layer);
                for (int w = -1; w <= 1; w += 2)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        wheel.layer = layer;
                        wheel.transform.SetParent(coach.transform, false);
                        wheel.transform.localPosition = new Vector3(side * BroadGaugeHalf, 0.40f, bz + w * 0.95f);
                        wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        wheel.transform.localScale = new Vector3(0.80f, 0.14f, 0.80f);
                        if (steelMat != null) wheel.GetComponent<MeshRenderer>().sharedMaterial = steelMat;
                    }
                }
            }

            CreateBlock(coach.transform, "CoachUnderframe", new Vector3(0f, 1.00f, 0f), new Vector3(2.9f, 0.40f, 18.2f), steelMat, layer);
            CreateBlock(coach.transform, "CoachBody", new Vector3(0f, 2.30f, 0f), new Vector3(2.96f, 2.25f, 17.8f), blueMat, layer);
            CreateBlock(coach.transform, "WindowBand", new Vector3(0f, 2.55f, 0f), new Vector3(3.00f, 0.72f, 16.4f), glassMat, layer);
            CreateBlock(coach.transform, "CreamStripe", new Vector3(0f, 1.92f, 0f), new Vector3(3.00f, 0.22f, 17.82f), creamMat, layer);
            CreateBlock(coach.transform, "CoachRoof", new Vector3(0f, 3.55f, 0f), new Vector3(2.70f, 0.34f, 17.6f), steelMat, layer);
            // Gangway connectors
            for (int end = -1; end <= 1; end += 2)
            {
                CreateBlock(coach.transform, $"Vestibule_{end}", new Vector3(0f, 2.15f, end * 9.35f), new Vector3(1.1f, 1.95f, 0.9f), steelMat, layer);
            }
            return coach;
        }

        private static void BuildKatpadiJunctionStation(
            Vector3 stationPos,
            Vector3 trackDir,
            Transform stationParent,
            Transform platformsParent,
            Transform signboardsParent,
            Material concreteMat,
            Material steelMat,
            Material creamMat,
            Material terracottaMat,
            Material yellowSignMat,
            Material glassMat,
            Material exteriorPadMat,
            int layer
        )
        {
            var stRoot = new GameObject("KatpadiJunction_Complex") { layer = layer };
            stRoot.transform.SetParent(stationParent, false);
            stRoot.transform.position = stationPos;
            stRoot.transform.rotation = Quaternion.LookRotation(trackDir, Vector3.up);

            // Station ground apron outside VIT campus
            CreateBlock(stRoot.transform, "StationGroundApron", new Vector3(0f, -0.04f, 0f), new Vector3(72f, 0.08f, 260f), exteriorPadMat, layer);

            // Main Katpadi Junction Station Building & Entrance Portico (South side of PF 1)
            CreateBlock(stRoot.transform, "MainStationHall", new Vector3(-22f, 4.2f, 0f), new Vector3(16f, 8.4f, 78f), creamMat, layer);
            CreateBlock(stRoot.transform, "MainStationRoof", new Vector3(-22f, 8.8f, 0f), new Vector3(17.5f, 0.8f, 80f), terracottaMat, layer);
            CreateBlock(stRoot.transform, "EntrancePortico", new Vector3(-32.5f, 3.2f, 0f), new Vector3(7.0f, 6.4f, 24f), concreteMat, layer);
            CreateBlock(stRoot.transform, "PorticoRoof", new Vector3(-32.5f, 6.7f, 0f), new Vector3(8.5f, 0.7f, 26f), terracottaMat, layer);
            CreateBlock(stRoot.transform, "WaitingHallGlass", new Vector3(-30.1f, 3.2f, 0f), new Vector3(0.3f, 3.8f, 48f), glassMat, layer);

            // Prominent "KATPADI JUNCTION" Station Nameboard on main building & platforms
            CreateBoard(signboardsParent, "Katpadi_MainSignboard", "<b>KATPADI JUNCTION</b>\n<size=70%>SOUTHERN RAILWAY</size>", stationPos + Vector3.up * 10.6f, stRoot.transform.rotation, 18f, 3.6f, yellowSignMat, Color.black, layer);

            // 5 Verified Platforms (PF 1 to PF 5) with platform roofs/canopies & Indian Railways yellow boards
            float[] platformXOffsets = { -10.0f, 0.0f, 10.0f, 20.0f, 30.0f };
            for (int p = 0; p < platformXOffsets.Length; p++)
            {
                float px = platformXOffsets[p];
                string pfName = $"Platform_{p + 1}";
                var pf = new GameObject(pfName) { layer = layer };
                pf.transform.SetParent(platformsParent, false);
                pf.transform.position = stationPos + stRoot.transform.rotation * new Vector3(px, 0f, 0f);
                pf.transform.rotation = stRoot.transform.rotation;

                CreateBlock(pf.transform, "PlatformDeck", new Vector3(0f, 0.55f, 0f), new Vector3(4.6f, 1.1f, 220f), concreteMat, layer);
                CreateBlock(pf.transform, "PlatformCanopy", new Vector3(0f, 4.4f, 0f), new Vector3(4.2f, 0.25f, 140f), steelMat, layer);
                for (int col = -60; col <= 60; col += 20)
                {
                    CreateBlock(pf.transform, $"CanopyCol_{col}", new Vector3(0f, 2.7f, col), new Vector3(0.30f, 3.3f, 0.30f), steelMat, layer);
                }

                Vector3 signWorldPos = pf.transform.position + pf.transform.forward * 65f + Vector3.up * 3.4f;
                CreateBoard(signboardsParent, $"PF_{p + 1}_Board", $"<b>PF {p + 1}</b>\n<size=65%>KATPADI JN</size>", signWorldPos, pf.transform.rotation, 4.2f, 1.5f, yellowSignMat, Color.black, layer);
            }

            // Foot Overbridge (FOB) spanning across all 5 platforms
            CreateBlock(stRoot.transform, "FootOverbridge_Deck", new Vector3(10f, 6.4f, -15f), new Vector3(48f, 0.45f, 3.6f), steelMat, layer);
            CreateBlock(stRoot.transform, "FootOverbridge_Roof", new Vector3(10f, 8.9f, -15f), new Vector3(48f, 0.25f, 3.8f), terracottaMat, layer);
            CreateBlock(stRoot.transform, "FOB_RampWest", new Vector3(-12f, 3.4f, -15f), new Vector3(4.0f, 6.2f, 3.6f), concreteMat, layer);
        }

        private static void CreateBoard(Transform parent, string name, string text, Vector3 pos, Quaternion rot, float w, float h, Material bgMat, Color textColor, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;

            CreateBlock(go.transform, "BoardBacking", Vector3.zero, new Vector3(w, h, 0.22f), bgMat, layer);
            for (int side = 0; side < 2; side++)
            {
                var tGo = new GameObject($"Text_{side}") { layer = layer };
                tGo.transform.SetParent(go.transform, false);
                tGo.transform.localPosition = new Vector3(0f, 0f, side == 0 ? -0.14f : 0.14f);
                tGo.transform.localRotation = side == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                var tmp = tGo.AddComponent<TextMeshPro>();
                var fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                if (fontAsset != null) tmp.font = fontAsset;
                tmp.rectTransform.sizeDelta = new Vector2(w * 0.92f, h * 0.85f);
                tmp.text = text;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 1.5f;
                tmp.fontSizeMax = h * 4.5f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = textColor;
            }
        }

        private static GameObject CreateGroup(Transform parent, string name, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            return go;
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

        private static void CreateMeshObject(Transform parent, string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris, Material mat, int layer)
        {
            if (verts.Count < 4 || tris.Count < 3) return;
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            var mesh = new Mesh
            {
                name = name,
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32,
                vertices = verts.ToArray(),
                uv = uvs.ToArray(),
                triangles = tris.ToArray()
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddOrientedBox(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 center, Vector3 fwd, Vector3 right, float width, float height, float depth)
        {
            Vector3 hx = right * (width * 0.5f);
            Vector3 hy = Vector3.up * (height * 0.5f);
            Vector3 hz = fwd * (depth * 0.5f);

            // Top face
            AddQuad(verts, uvs, tris, center - hx + hy - hz, center - hx + hy + hz, center + hx + hy + hz, center + hx + hy - hz);
            // Left & Right faces
            AddQuad(verts, uvs, tris, center - hx - hy - hz, center - hx - hy + hz, center - hx + hy + hz, center - hx + hy - hz);
            AddQuad(verts, uvs, tris, center + hx + hy - hz, center + hx + hy + hz, center + hx - hy + hz, center + hx - hy - hz);
            // Front & Back faces
            AddQuad(verts, uvs, tris, center - hx - hy + hz, center + hx - hy + hz, center + hx + hy + hz, center - hx + hy + hz);
            AddQuad(verts, uvs, tris, center + hx - hy - hz, center - hx - hy - hz, center - hx + hy - hz, center + hx + hy - hz);
        }

        private static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }
    }
}
