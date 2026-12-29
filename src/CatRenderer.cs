using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace CatCursor
{
    public static class CatRenderer
    {
        private static readonly Vec3 CamDir = new Vec3(0f, MathUtil.SIN_ELEV, MathUtil.COS_ELEV).Normalized();
        private static readonly Color BoneSpine = Color.FromArgb(234, 183, 60);  // #EAB73C
        private static readonly Color BoneEar = Color.FromArgb(95, 211, 141);    // #5FD38D
        private static readonly Color BoneLeft = Color.FromArgb(51, 181, 229);   // #33B5E5
        private static readonly Color BoneRight = Color.FromArgb(255, 93, 115);  // #FF5D73
        private static readonly Color BoneTail = Color.FromArgb(176, 124, 255);  // #B07CFF

        private struct DrawItem : IComparable<DrawItem>
        {
            public float Depth;
            public Action<Graphics> Draw;

            public int CompareTo(DrawItem other)
            {
                return Depth.CompareTo(other.Depth);
            }
        }

        public static void ConfigureGraphics(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        public static void Render(
            Graphics g,
            CatPose pose,
            CatSkeleton skel,
            CatCoat coat,
            float originX,
            float originY,
            float scale,
            bool showOutline,
            bool showShadow,
            bool showBones)
        {
            Render(g, pose, skel, coat, originX, originY, scale, showOutline, showShadow, showBones, null);
        }

        public static void Render(
            Graphics g,
            CatPose pose,
            CatSkeleton skel,
            CatCoat coat,
            float originX,
            float originY,
            float scale,
            bool showOutline,
            bool showShadow,
            bool showBones,
            KeyboardDeskState deskState)
        {
            ConfigureGraphics(g);
            skel.Evaluate(pose);

            bool deskActive = pose.DeskPresence > 0.02f;

            // Project key points
            float shX, shY, shD;
            MathUtil.Project(skel.ShadowCenter, scale, originX, originY, out shX, out shY, out shD);

            // Pass 1: Soft elliptical ground shadow
            if (showShadow && !deskActive)
            {
                DrawGroundShadow(g, shX, shY, scale, pose.ShadowScale);
            }

            if (deskActive)
            {
                // Draw subtle workstation floor shadow + cute office chair backrest behind the cat
                DrawDeskBackground(g, originX, originY, scale, pose.DeskPresence, pose.TypingLeanX, showOutline, showShadow);
            }

            // Pass 2: Seamless thick die-cut sticker outline (#F6F6F3)
            if (showOutline)
            {
                float pad = CatSkeleton.OUTLINE_WIDTH * scale;
                DrawStickerSilhouette(g, pose, skel, coat.Sticker, originX, originY, scale, pad, !deskActive);
            }

            // Pass 3: Depth-sorted 3D body parts + fur details
            List<DrawItem> items = new List<DrawItem>(48);
            CollectBodyDrawItems(items, pose, skel, coat, originX, originY, scale, !deskActive);
            items.Sort();
            for (int i = 0; i < items.Count; i++)
            {
                items[i].Draw(g);
            }

            // Pass 3.5: 2.5D Office Desk + Mini Monitor + Steaming Mug + Real Labeled Keyboard + Foreground Typing Paws!
            if (deskActive)
            {
                DrawOfficeWorkstationForeground(g, pose, skel, coat, deskState, originX, originY, scale, showOutline);
            }

            // Pass 4: Expressive FX overlays
            DrawImpactBurst(g, skel.PawFL, pose.ImpactL, originX, originY, scale);
            DrawImpactBurst(g, skel.PawFR, pose.ImpactR, originX, originY, scale);

            float headSx, headSy, headD;
            MathUtil.Project(skel.Head, scale, originX, originY, out headSx, out headSy, out headD);

            if (pose.PurrFx > 0.01f)
            {
                DrawPurrFx(g, skel, pose.PurrFx, pose.PurrPhase, originX, originY, scale);
            }
            if (pose.SleepZzz > 0.01f)
            {
                DrawSleepZzz(g, headSx, headSy - 16f * scale, pose.SleepZzz, pose.ZzzPhase, scale, coat.Sticker);
            }
            if (pose.DizzyStars > 0.01f)
            {
                DrawDizzyStars(g, headSx, headSy - 18f * scale, pose.DizzyStars, pose.StarsPhase, scale);
            }
            if (pose.MeowBubble > 0.01f)
            {
                DrawMeowBubble(g, headSx, headSy - 26f * scale, pose.MeowBubble, pose.MeowLoud, pose.BoilTime, scale);
            }

            // Optional Pass 5: Color-coded 3D skeleton bones overlay
            if (showBones)
            {
                DrawBonesOverlay(g, skel, originX, originY, scale);
            }
        }

        private static void DrawGroundShadow(Graphics g, float cx, float cy, float scale, float shadowScale)
        {
            float rx = 25.5f * scale * shadowScale;
            float ry = rx * MathUtil.SIN_ELEV * 1.08f;
            if (rx < 2f || ry < 1f) return;

            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                using (PathGradientBrush pgb = new PathGradientBrush(path))
                {
                    pgb.CenterColor = Color.FromArgb(46, 0, 0, 0);
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, 0, 0, 0) };
                    pgb.FocusScales = new PointF(0.35f, 0.35f);
                    g.FillPath(pgb, path);
                }
            }
        }

        private static void DrawStickerSilhouette(
            Graphics g, CatPose pose, CatSkeleton skel, Color stickerColor,
            float ox, float oy, float scale, float pad, bool includeFrontLegs)
        {
            using (SolidBrush br = new SolidBrush(stickerColor))
            {
                // Tail outline
                for (int i = 0; i < CatSkeleton.TAIL_N; i++)
                {
                    float x0, y0, d0, x1, y1, d1;
                    MathUtil.Project(skel.Tail[i], scale, ox, oy, out x0, out y0, out d0);
                    MathUtil.Project(skel.Tail[i + 1], scale, ox, oy, out x1, out y1, out d1);
                    float r = (skel.TailRadius[i] + skel.TailRadius[i + 1]) * 0.5f * scale + pad;
                    DrawCapsule(g, br, x0, y0, x1, y1, r);
                }

                // 4 organic 3-segment digitigrade legs outline
                if (includeFrontLegs)
                {
                    DrawLegOutline(g, br, skel.ShoulderFL, skel.ElbowFL, skel.WristFL, skel.PawFL, true, ox, oy, scale, pad);
                    DrawLegOutline(g, br, skel.ShoulderFR, skel.ElbowFR, skel.WristFR, skel.PawFR, true, ox, oy, scale, pad);
                }
                DrawLegOutline(g, br, skel.HipBL, skel.KneeBL, skel.HockBL, skel.PawBL, false, ox, oy, scale, pad);
                DrawLegOutline(g, br, skel.HipBR, skel.KneeBR, skel.HockBR, skel.PawBR, false, ox, oy, scale, pad);

                // Torso outline (pelvis -> midSpine -> chest -> neck)
                float px, py, pd, mx, my, md, cx, cy, cd, nx, ny, nd, hx, hy, hd;
                MathUtil.Project(skel.Pelvis, scale, ox, oy, out px, out py, out pd);
                MathUtil.Project(skel.MidSpine, scale, ox, oy, out mx, out my, out md);
                MathUtil.Project(skel.Chest, scale, ox, oy, out cx, out cy, out cd);
                MathUtil.Project(skel.Neck, scale, ox, oy, out nx, out ny, out nd);
                MathUtil.Project(skel.Head, scale, ox, oy, out hx, out hy, out hd);

                float pelR = CatSkeleton.PELVIS_R * scale * (1f + pose.CurlBall * 0.12f) + pad;
                float chR = CatSkeleton.CHEST_R * scale * (1f + pose.CurlBall * 0.14f) + pad;
                float midR = (pelR + chR) * 0.52f;

                DrawCapsule(g, br, px, py, mx, my, midR);
                DrawCapsule(g, br, mx, my, cx, cy, midR);
                FillCircle(g, br, px, py, pelR);
                FillCircle(g, br, cx, cy, chR);
                DrawCapsule(g, br, cx, cy, hx, hy, 7.6f * scale + pad);

                // Skull ellipse outline
                float rx, ry, rotDeg;
                ComputeSkullEllipse(skel, scale, out rx, out ry, out rotDeg);
                DrawRotatedEllipse(g, br, hx, hy, rx + pad, ry + pad, rotDeg);

                // Ears outline
                DrawEarShape(g, br, skel.EarLBase, skel.EarLTip, skel.EarLOuter, skel.EarLInner, ox, oy, scale, pad, stickerColor);
                DrawEarShape(g, br, skel.EarRBase, skel.EarRTip, skel.EarROuter, skel.EarRInner, ox, oy, scale, pad, stickerColor);
            }
        }

        private static void CollectBodyDrawItems(
            List<DrawItem> items, CatPose pose, CatSkeleton skel, CatCoat coat,
            float ox, float oy, float scale, bool includeFrontLegs)
        {
            // 1. Tail segments (sorted individually so tucked tail wraps smoothly)
            for (int i = 0; i < CatSkeleton.TAIL_N; i++)
            {
                int idx = i;
                float x0, y0, d0, x1, y1, d1;
                MathUtil.Project(skel.Tail[idx], scale, ox, oy, out x0, out y0, out d0);
                MathUtil.Project(skel.Tail[idx + 1], scale, ox, oy, out x1, out y1, out d1);
                float r0 = skel.TailRadius[idx] * scale;
                float r1 = skel.TailRadius[idx + 1] * scale;
                float avgDepth = (d0 + d1) * 0.5f;

                items.Add(new DrawItem
                {
                    Depth = avgDepth,
                    Draw = delegate(Graphics g)
                    {
                        Color segColor = coat.Fur;
                        if (coat.Stripe.HasValue && (idx % 2 == 1) && idx >= 2)
                        {
                            segColor = coat.Stripe.Value;
                        }
                        else if (coat.SecondaryPatch.HasValue && idx >= 7)
                        {
                            segColor = coat.SecondaryPatch.Value;
                        }
                        using (SolidBrush b = new SolidBrush(segColor))
                        {
                            DrawTaperedCapsule(g, b, x0, y0, r0, x1, y1, r1);
                        }
                        // Subtle rim highlight along upper tail edge
                        if (idx >= 2 && idx <= 9)
                        {
                            using (Pen rp = new Pen(Color.FromArgb(90, coat.Rim), Math.Max(1f, 0.9f * scale)))
                            {
                                rp.StartCap = LineCap.Round;
                                rp.EndCap = LineCap.Round;
                                g.DrawLine(rp, x0, y0 - r0 * 0.35f, x1, y1 - r1 * 0.35f);
                            }
                        }
                    }
                });
            }

            // 2. 4 organic 3-segment digitigrade legs with plush shoulder/haunch taper + cushioned paws
            if (includeFrontLegs)
            {
                AddLegItems(items, skel.ShoulderFL, skel.ElbowFL, skel.WristFL, skel.PawFL, coat, ox, oy, scale, true);
                AddLegItems(items, skel.ShoulderFR, skel.ElbowFR, skel.WristFR, skel.PawFR, coat, ox, oy, scale, true);
            }
            AddLegItems(items, skel.HipBL, skel.KneeBL, skel.HockBL, skel.PawBL, coat, ox, oy, scale, false);
            AddLegItems(items, skel.HipBR, skel.KneeBR, skel.HockBR, skel.PawBR, coat, ox, oy, scale, false);

            // 3. Torso (Pelvis, MidSpine bridge, Chest)
            float px, py, pd, mx, my, md, cx, cy, cd, hx, hy, hd;
            MathUtil.Project(skel.Pelvis, scale, ox, oy, out px, out py, out pd);
            MathUtil.Project(skel.MidSpine, scale, ox, oy, out mx, out my, out md);
            MathUtil.Project(skel.Chest, scale, ox, oy, out cx, out cy, out cd);
            MathUtil.Project(skel.Head, scale, ox, oy, out hx, out hy, out hd);

            float pelR = CatSkeleton.PELVIS_R * scale * (1f + pose.CurlBall * 0.14f);
            float chR = CatSkeleton.CHEST_R * scale * (1f + pose.CurlBall * 0.16f);
            float midR = (pelR + chR) * 0.52f;

            // Torso body unit sorted by mid-body depth
            items.Add(new DrawItem
            {
                Depth = md,
                Draw = delegate(Graphics g)
                {
                    using (GraphicsPath torsoPath = BuildTorsoPath(px, py, pelR, mx, my, midR, cx, cy, chR, hx, hy, 7.6f * scale))
                    {
                        using (SolidBrush furBrush = new SolidBrush(coat.Fur))
                        {
                            g.FillPath(furBrush, torsoPath);
                        }

                        // Clip markings (stripes, calico patches, tuxedo chest) cleanly inside torso silhouette
                        GraphicsState st = g.Save();
                        g.SetClip(torsoPath, CombineMode.Intersect);

                        if (coat.Stripe.HasValue)
                        {
                            DrawTorsoStripes(g, skel, coat.Stripe.Value, ox, oy, scale);
                        }
                        if (coat.SecondaryPatch.HasValue)
                        {
                            using (SolidBrush pb = new SolidBrush(coat.SecondaryPatch.Value))
                            {
                                FillCircle(g, pb, px - 2f * scale, py - 3f * scale, pelR * 0.85f);
                            }
                        }
                        if (coat.BellyPatch.HasValue)
                        {
                            // Tuxedo white bib on front chest
                            Vec3 bib3 = skel.Chest + (skel.Head - skel.Chest).Normalized() * 1.5f;
                            float bx, by, bd;
                            MathUtil.Project(bib3, scale, ox, oy, out bx, out by, out bd);
                            using (SolidBrush bb = new SolidBrush(coat.BellyPatch.Value))
                            {
                                FillCircle(g, bb, bx, by + 2.5f * scale, chR * 0.55f);
                            }
                        }

                        // Subtle soft rim shading contour for depth (velvety and clean during motion)
                        using (Pen rimPen = new Pen(Color.FromArgb(42, coat.Rim), Math.Max(0.9f, 1.0f * scale)))
                        {
                            rimPen.StartCap = LineCap.Round;
                            rimPen.EndCap = LineCap.Round;
                            g.DrawArc(rimPen, px - pelR * 0.65f, py - pelR * 0.65f, pelR * 1.3f, pelR * 1.3f, 145f, 55f);
                        }

                        g.Restore(st);
                    }
                }
            });

            // 4. Ears (depth-sorted relative to skull so far ear sits behind skull, near ear sits smoothly at edge)
            AddEarItem(items, skel.EarLBase, skel.EarLTip, skel.EarLOuter, skel.EarLInner, coat, ox, oy, scale, false);
            AddEarItem(items, skel.EarRBase, skel.EarRTip, skel.EarROuter, skel.EarRInner, coat, ox, oy, scale, true);

            // 5. Skull + Face (Eyes, Tabby Forehead Stripes, Mouth, Forehead Loading Spinner)
            items.Add(new DrawItem
            {
                Depth = hd + 1.2f, // Slightly biased forward so neck doesn't poke over face
                Draw = delegate(Graphics g)
                {
                    float rx, ry, rotDeg;
                    ComputeSkullEllipse(skel, scale, out rx, out ry, out rotDeg);

                    using (GraphicsPath skullPath = CreateRotatedEllipsePath(hx, hy, rx, ry, rotDeg))
                    {
                        using (SolidBrush furBrush = new SolidBrush(coat.Fur))
                        {
                            g.FillPath(furBrush, skullPath);
                        }

                        // Clipped head markings (tabby stripes, calico forehead patch)
                        GraphicsState st = g.Save();
                        g.SetClip(skullPath, CombineMode.Intersect);
                        if (coat.Stripe.HasValue)
                        {
                            DrawHeadStripes(g, skel, coat.Stripe.Value, ox, oy, scale);
                        }
                        if (coat.SecondaryPatch.HasValue)
                        {
                            Vec3 patchW = skel.Head + skel.HeadUp * 4.5f + skel.HeadRight * 5.2f;
                            float ptx, pty, ptd;
                            MathUtil.Project(patchW, scale, ox, oy, out ptx, out pty, out ptd);
                            using (SolidBrush pb = new SolidBrush(coat.SecondaryPatch.Value))
                            {
                                FillCircle(g, pb, ptx, pty, 7.5f * scale);
                            }
                        }
                        g.Restore(st);
                    }

                    // Facial features projected onto 3D skull front surface
                    DrawFace(g, pose, skel, coat, ox, oy, scale);
                }
            });
        }

        private static void AddLegItems(
            List<DrawItem> items, Vec3 root, Vec3 mid, Vec3 ankle, Vec3 paw,
            CatCoat coat, float ox, float oy, float scale, bool isFront)
        {
            float x0, y0, d0, x1, y1, d1, x2, y2, d2, x3, y3, d3;
            MathUtil.Project(root, scale, ox, oy, out x0, out y0, out d0);
            MathUtil.Project(mid, scale, ox, oy, out x1, out y1, out d1);
            MathUtil.Project(ankle, scale, ox, oy, out x2, out y2, out d2);
            MathUtil.Project(paw, scale, ox, oy, out x3, out y3, out d3);

            // Organic plush feline taper: wide muscular haunch/shoulder -> graceful knee/elbow -> slim hock/wrist -> soft bean paw!
            float rRoot = (isFront ? 6.2f : 7.6f) * scale;
            float rMid = (isFront ? 4.4f : 5.0f) * scale;
            float rAnkle = (isFront ? 3.4f : 3.3f) * scale;
            float rPaw = (isFront ? 3.5f : 3.4f) * scale;
            float legDepth = (d0 * 0.25f + d1 * 0.25f + d2 * 0.25f + d3 * 0.25f);

            items.Add(new DrawItem
            {
                Depth = legDepth,
                Draw = delegate(Graphics g)
                {
                    using (SolidBrush fur = new SolidBrush(coat.Fur))
                    {
                        DrawTaperedCapsule(g, fur, x0, y0, rRoot, x1, y1, rMid);
                        DrawTaperedCapsule(g, fur, x1, y1, rMid, x2, y2, rAnkle);
                        DrawTaperedCapsule(g, fur, x2, y2, rAnkle, x3, y3, rPaw);
                        FillCircle(g, fur, x3, y3, rPaw);
                    }
                    // Subtle soft rim definition along front leg crease / hind thigh curve so near leg reads cleanly against dark body
                    if (isFront || !coat.Stripe.HasValue)
                    {
                        using (Pen rp = new Pen(Color.FromArgb(68, coat.Rim), Math.Max(0.9f, 1.05f * scale)))
                        {
                            rp.StartCap = LineCap.Round;
                            rp.EndCap = LineCap.Round;
                            float mx = x1 + (x2 - x1) * 0.35f;
                            float my = y1 + (y2 - y1) * 0.35f;
                            g.DrawLine(rp, x1, y1, mx, my);
                        }
                    }
                    if (coat.HasWhitePaws)
                    {
                        using (SolidBrush wb = new SolidBrush(Color.FromArgb(248, 248, 245)))
                        {
                            DrawTaperedCapsule(g, wb, (x2 + x3) * 0.5f, (y2 + y3) * 0.5f, rAnkle * 0.92f, x3, y3, rPaw * 0.94f);
                        }
                    }
                    else if (coat.Stripe.HasValue)
                    {
                        using (Pen sp = new Pen(coat.Stripe.Value, Math.Max(1.0f, 1.5f * scale)))
                        {
                            sp.StartCap = LineCap.Round;
                            sp.EndCap = LineCap.Round;
                            float mx = (x0 + x1) * 0.5f;
                            float my = (y0 + y1) * 0.5f;
                            g.DrawLine(sp, mx - rMid * 0.55f, my, mx + rMid * 0.55f, my);
                            float mx2 = (x1 + x2) * 0.5f;
                            float my2 = (y1 + y2) * 0.5f;
                            g.DrawLine(sp, mx2 - rAnkle * 0.45f, my2, mx2 + rAnkle * 0.45f, my2);
                        }
                    }
                }
            });
        }

        private static void AddEarItem(
            List<DrawItem> items, Vec3 earBase, Vec3 tip, Vec3 outer, Vec3 inner,
            CatCoat coat, float ox, float oy, float scale, bool isRight)
        {
            float bx, by, bd, tx, ty, td;
            MathUtil.Project(earBase, scale, ox, oy, out bx, out by, out bd);
            MathUtil.Project(tip, scale, ox, oy, out tx, out ty, out td);

            items.Add(new DrawItem
            {
                Depth = (bd + td) * 0.5f,
                Draw = delegate(Graphics g)
                {
                    Color earColor = coat.Fur;
                    if (coat.SecondaryPatch.HasValue && isRight)
                    {
                        earColor = coat.SecondaryPatch.Value;
                    }
                    else if (coat.Stripe.HasValue && coat.Id == CoatId.Calico && !isRight)
                    {
                        earColor = coat.Stripe.Value;
                    }

                    using (SolidBrush br = new SolidBrush(earColor))
                    {
                        DrawEarShape(g, br, earBase, tip, outer, inner, ox, oy, scale, 0f, earColor);
                    }

                    // Subtle inner ear rim highlight
                    Vec3 midInner = Vec3.Lerp(earBase, tip, 0.52f);
                    float ix, iy, id;
                    MathUtil.Project(midInner, scale, ox, oy, out ix, out iy, out id);
                    float facing = Vec3.Dot((tip - earBase).Normalized(), CamDir);
                    if (facing > -0.6f)
                    {
                        using (Pen rp = new Pen(Color.FromArgb(120, coat.Rim), Math.Max(1.0f, 1.15f * scale)))
                        {
                            rp.StartCap = LineCap.Round;
                            rp.EndCap = LineCap.Round;
                            g.DrawLine(rp, bx, by, ix, iy);
                        }
                    }
                }
            });
        }

        private static void DrawTorsoStripes(Graphics g, CatSkeleton skel, Color stripeColor, float ox, float oy, float scale)
        {
            // 4 arched dorsal stripes across the back (just like Orange striped cat!)
            using (Pen sp = new Pen(stripeColor, Math.Max(1.3f, 2.5f * scale)))
            {
                sp.StartCap = LineCap.Round;
                sp.EndCap = LineCap.Round;

                Vec3 spineDir = (skel.Chest - skel.Pelvis).Normalized();
                Vec3 up = new Vec3(0f, 1f, 0f);
                Vec3 side = Vec3.Cross(spineDir, up);
                if (side.LengthSq() < 0.01f) side = new Vec3(0f, 0f, 1f);
                side = side.Normalized();

                // Pick side facing camera
                float sideSign = Vec3.Dot(side, CamDir) >= 0f ? 1f : -1f;
                Vec3 visSide = side * sideSign;

                for (int i = 0; i < 4; i++)
                {
                    float t = 0.20f + i * 0.21f;
                    Vec3 topPt = Vec3.Lerp(skel.Pelvis, skel.Chest, t) + up * 7.8f;
                    Vec3 midPt = Vec3.Lerp(skel.Pelvis, skel.Chest, t) + visSide * 7.5f + up * 2.5f;
                    Vec3 lowPt = Vec3.Lerp(skel.Pelvis, skel.Chest, t) + visSide * 6.0f - up * 4.5f;

                    float x0, y0, d0, x1, y1, d1, x2, y2, d2;
                    MathUtil.Project(topPt, scale, ox, oy, out x0, out y0, out d0);
                    MathUtil.Project(midPt, scale, ox, oy, out x1, out y1, out d1);
                    MathUtil.Project(lowPt, scale, ox, oy, out x2, out y2, out d2);
                    g.DrawCurve(sp, new PointF[] { new PointF(x0, y0), new PointF(x1, y1), new PointF(x2, y2) }, 0.45f);
                }
            }
        }

        private static void DrawHeadStripes(Graphics g, CatSkeleton skel, Color stripeColor, float ox, float oy, float scale)
        {
            using (Pen sp = new Pen(stripeColor, Math.Max(1.1f, 1.75f * scale)))
            {
                sp.StartCap = LineCap.Round;
                sp.EndCap = LineCap.Round;

                // 3 cute tabby forehead M-stripes
                for (int i = -1; i <= 1; i++)
                {
                    Vec3 p0 = skel.Head + skel.HeadUp * (CatSkeleton.SKULL_RY * 0.92f) + skel.HeadRight * (i * 2.8f) + skel.HeadForward * 3.5f;
                    Vec3 p1 = skel.Head + skel.HeadUp * (CatSkeleton.SKULL_RY * 0.46f) + skel.HeadRight * (i * 2.2f) + skel.HeadForward * 9.8f;
                    if (Vec3.Dot((p1 - skel.Head).Normalized(), CamDir) > -0.1f)
                    {
                        float x0, y0, d0, x1, y1, d1;
                        MathUtil.Project(p0, scale, ox, oy, out x0, out y0, out d0);
                        MathUtil.Project(p1, scale, ox, oy, out x1, out y1, out d1);
                        g.DrawLine(sp, x0, y0, x1, y1);
                    }
                }

                // 2 cheek stripes on each visible cheek
                for (int side = -1; side <= 1; side += 2)
                {
                    Vec3 cheekNormal = (skel.HeadRight * side * 0.85f + skel.HeadForward * 0.5f).Normalized();
                    if (Vec3.Dot(cheekNormal, CamDir) > 0.12f)
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            float dy = -1.6f - k * 2.6f;
                            Vec3 c0 = skel.Head + skel.HeadRight * (side * 8.2f) + skel.HeadForward * 7.2f + skel.HeadUp * dy;
                            Vec3 c1 = skel.Head + skel.HeadRight * (side * 10.6f) + skel.HeadForward * 1.5f + skel.HeadUp * (dy + 0.6f);
                            float x0, y0, d0, x1, y1, d1;
                            MathUtil.Project(c0, scale, ox, oy, out x0, out y0, out d0);
                            MathUtil.Project(c1, scale, ox, oy, out x1, out y1, out d1);
                            g.DrawLine(sp, x0, y0, x1, y1);
                        }
                    }
                }
            }
        }

        private static void DrawFace(
            Graphics g, CatPose pose, CatSkeleton skel, CatCoat coat,
            float ox, float oy, float scale)
        {
            // Left and right eye centers on front 3D skull ellipsoid
            DrawSingleEye(g, pose, skel, coat, -1f, ox, oy, scale);
            DrawSingleEye(g, pose, skel, coat, 1f, ox, oy, scale);

            // Mouth when meowing / yawning
            if (pose.MouthOpen > 0.05f)
            {
                Vec3 mouthPos = skel.Head
                    + skel.HeadForward * (CatSkeleton.SKULL_RX * 0.86f)
                    - skel.HeadUp * (CatSkeleton.SKULL_RY * 0.30f);
                Vec3 mouthNormal = (mouthPos - skel.Head).Normalized();
                float mFacing = Vec3.Dot(mouthNormal, CamDir);
                if (mFacing > 0.08f)
                {
                    float mx, my, md;
                    MathUtil.Project(mouthPos, scale, ox, oy, out mx, out my, out md);
                    float mw = 3.2f * scale * MathUtil.Clamp(mFacing * 1.25f, 0.35f, 1f);
                    float mh = (1.6f + 3.0f * pose.MouthOpen) * scale;

                    using (SolidBrush mb = new SolidBrush(coat.Mouth))
                    {
                        g.FillEllipse(mb, mx - mw, my - mh * 0.55f, mw * 2f, mh * 1.2f);
                    }
                    // Pink tongue
                    using (SolidBrush tb = new SolidBrush(coat.Tongue))
                    {
                        g.FillEllipse(tb, mx - mw * 0.65f, my + mh * 0.02f, mw * 1.3f, mh * 0.62f);
                    }
                    // Two tiny white fangs
                    if (pose.MouthOpen > 0.32f && mFacing > 0.25f)
                    {
                        using (SolidBrush fb = new SolidBrush(Color.White))
                        {
                            float fw = 0.85f * scale;
                            float fh = 1.4f * scale;
                            PointF[] fangL = new PointF[]
                            {
                                new PointF(mx - mw * 0.55f - fw * 0.5f, my - mh * 0.45f),
                                new PointF(mx - mw * 0.55f + fw * 0.5f, my - mh * 0.45f),
                                new PointF(mx - mw * 0.55f, my - mh * 0.45f + fh)
                            };
                            PointF[] fangR = new PointF[]
                            {
                                new PointF(mx + mw * 0.55f - fw * 0.5f, my - mh * 0.45f),
                                new PointF(mx + mw * 0.55f + fw * 0.5f, my - mh * 0.45f),
                                new PointF(mx + mw * 0.55f, my - mh * 0.45f + fh)
                            };
                            g.FillPolygon(fb, fangL);
                            g.FillPolygon(fb, fangR);
                        }
                    }
                }
            }

            // Forehead Loading Spinner (8 spokes)
            if (pose.LoadingSpinner > 0.01f)
            {
                Vec3 spinPos = skel.Head
                    + skel.HeadForward * (CatSkeleton.SKULL_RX * 0.78f)
                    + skel.HeadUp * (CatSkeleton.SKULL_RY * 0.48f);
                float sFacing = Vec3.Dot((spinPos - skel.Head).Normalized(), CamDir);
                if (sFacing > 0.05f)
                {
                    float sx, sy, sd;
                    MathUtil.Project(spinPos, scale, ox, oy, out sx, out sy, out sd);
                    DrawForeheadSpinner(g, sx, sy, pose.LoadingPhase, pose.LoadingSpinner, sFacing, scale, coat);
                }
            }
        }

        private static void DrawSingleEye(
            Graphics g, CatPose pose, CatSkeleton skel, CatCoat coat,
            float sideSign, float ox, float oy, float scale)
        {
            // Place eye cleanly on skull front-side surface
            Vec3 eyeLocal = skel.HeadForward * (CatSkeleton.SKULL_RX * 0.82f)
                + skel.HeadUp * (CatSkeleton.SKULL_RY * 0.04f)
                + skel.HeadRight * (sideSign * CatSkeleton.SKULL_RZ * 0.42f);
            Vec3 eyePos = skel.Head + eyeLocal;
            Vec3 eyeNormal = eyeLocal.Normalized();

            float facing = Vec3.Dot(eyeNormal, CamDir);
            if (facing < 0.06f) return;

            float ex, ey, ed;
            MathUtil.Project(eyePos, scale, ox, oy, out ex, out ey, out ed);

            // Foreshorten eye width naturally near profile edge
            float foreshorten = MathUtil.Clamp((float)Math.Pow(facing, 0.65), 0.24f, 1.0f);
            float baseRx = 3.05f * scale * foreshorten;
            float baseRy = 3.45f * scale;

            if (pose.EyeMode == EyeMode.Sleep)
            {
                // Peaceful downward sleeping eyelid curve (like step_4.png)
                using (Pen lidPen = new Pen(coat.Lid, Math.Max(1.3f, 1.55f * scale)))
                {
                    lidPen.StartCap = LineCap.Round;
                    lidPen.EndCap = LineCap.Round;
                    g.DrawArc(lidPen, ex - baseRx, ey - baseRy * 0.55f, baseRx * 2f, baseRy * 1.15f, 18f, 144f);
                }
                return;
            }

            if (pose.EyeMode == EyeMode.Happy)
            {
                // Joyful ^ ^ curved happy eye
                using (Pen hapPen = new Pen(coat.IsRingEye ? coat.Eye : coat.Lid, Math.Max(1.4f, 1.65f * scale)))
                {
                    hapPen.StartCap = LineCap.Round;
                    hapPen.EndCap = LineCap.Round;
                    g.DrawArc(hapPen, ex - baseRx, ey - baseRy * 0.35f, baseRx * 2f, baseRy * 1.25f, 200f, 140f);
                }
                return;
            }

            if (pose.EyeMode == EyeMode.Dizzy)
            {
                // Rotating spiral dizzy eye
                Color spColor = coat.IsRingEye ? coat.Eye : coat.Lid;
                using (Pen spPen = new Pen(spColor, Math.Max(1.1f, 1.25f * scale)))
                {
                    spPen.StartCap = LineCap.Round;
                    spPen.EndCap = LineCap.Round;
                    PointF[] pts = new PointF[22];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        float t = (float)i / (pts.Length - 1);
                        float ang = pose.DizzyPhase * sideSign + t * MathUtil.TWO_PI * 1.85f;
                        float r = t * 1.05f;
                        pts[i] = new PointF(
                            ex + (float)Math.Cos(ang) * baseRx * r,
                            ey + (float)Math.Sin(ang) * baseRy * r);
                    }
                    g.DrawLines(spPen, pts);
                }
                return;
            }

            // Normal eye with blink squash
            float open = MathUtil.Clamp01(pose.EyeOpen);
            if (open < 0.14f)
            {
                using (Pen blinkPen = new Pen(coat.Lid, Math.Max(1.3f, 1.55f * scale)))
                {
                    blinkPen.StartCap = LineCap.Round;
                    blinkPen.EndCap = LineCap.Round;
                    g.DrawLine(blinkPen, ex - baseRx, ey, ex + baseRx, ey);
                }
                return;
            }

            float ry = baseRy * open;
            float gx = MathUtil.Clamp(pose.LookX, -1f, 1f) * baseRx * 0.28f;
            float gy = MathUtil.Clamp(pose.LookY, -1f, 1f) * ry * 0.25f;

            if (coat.IsRingEye)
            {
                // Iconic Black Cat luminous golden-amber ring eye with deep black center!
                using (SolidBrush eb = new SolidBrush(coat.Eye))
                {
                    g.FillEllipse(eb, ex - baseRx, ey - ry, baseRx * 2f, ry * 2f);
                }
                float prx = baseRx * 0.62f;
                float pry = ry * 0.65f;
                using (SolidBrush pb = new SolidBrush(coat.Pupil.HasValue ? coat.Pupil.Value : coat.Fur))
                {
                    g.FillEllipse(pb, ex + gx - prx, ey + gy - pry, prx * 2f, pry * 2f);
                }
            }
            else
            {
                // Orange Tabby / White / Calico expressive eye with crisp sclera + dark pupil + tiny glint
                using (SolidBrush eb = new SolidBrush(coat.Eye))
                {
                    g.FillEllipse(eb, ex - baseRx, ey - ry, baseRx * 2f, ry * 2f);
                }
                if (coat.Pupil.HasValue)
                {
                    float prx = baseRx * 0.64f;
                    float pry = ry * 0.72f;
                    using (SolidBrush pb = new SolidBrush(coat.Pupil.Value))
                    {
                        g.FillEllipse(pb, ex + gx - prx, ey + gy - pry, prx * 2f, pry * 2f);
                    }
                    // Tiny specular glint
                    if (scale >= 0.7f && open > 0.6f)
                    {
                        float gr = Math.Max(0.75f, 0.75f * scale);
                        using (SolidBrush gb = new SolidBrush(Color.White))
                        {
                            g.FillEllipse(gb, ex + gx - prx * 0.35f - gr * 0.5f, ey + gy - pry * 0.42f - gr * 0.5f, gr, gr);
                        }
                    }
                }
            }
        }

        private static void DrawForeheadSpinner(
            Graphics g, float cx, float cy, float phase, float alpha, float facing, float scale, CatCoat coat)
        {
            const int spokes = 8;
            float rIn = 2.0f * scale;
            float rOut = 4.9f * scale;
            float xSquash = MathUtil.Clamp(facing * 1.15f, 0.4f, 1.0f);
            float w = Math.Max(1.1f, 1.45f * scale);

            for (int i = 0; i < spokes; i++)
            {
                float frac = (float)i / spokes;
                float ang = phase + frac * MathUtil.TWO_PI;
                // Leading spoke brightest, trailing spokes fade cleanly
                float lum = 0.22f + 0.78f * frac;
                Color c = LerpColor(coat.SpinDark, coat.SpinLight, lum);
                int a = (int)(255 * alpha * (0.35f + 0.65f * frac));

                float cos = (float)Math.Cos(ang) * xSquash;
                float sin = (float)Math.Sin(ang);
                using (Pen p = new Pen(Color.FromArgb(a, c), w))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawLine(p, cx + cos * rIn, cy + sin * rIn, cx + cos * rOut, cy + sin * rOut);
                }
            }
        }

        private static void DrawImpactBurst(Graphics g, Vec3 pawWorld, float strength, float ox, float oy, float scale)
        {
            if (strength <= 0.02f) return;
            float px, py, pd;
            MathUtil.Project(pawWorld, scale, ox, oy, out px, out py, out pd);

            int alpha = (int)(210 * MathUtil.Clamp01(strength));
            using (Pen p = new Pen(Color.FromArgb(alpha, 38, 38, 36), Math.Max(1.2f, 1.5f * scale)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                float spread = (1.1f - strength * 0.35f) * scale;
                for (int i = 0; i < 5; i++)
                {
                    float ang = -MathUtil.PI * 0.9f + i * (MathUtil.PI * 0.45f);
                    float r0 = 5.5f * spread;
                    float r1 = 11.5f * spread;
                    g.DrawLine(p,
                        px + (float)Math.Cos(ang) * r0, py + (float)Math.Sin(ang) * r0 * 0.6f,
                        px + (float)Math.Cos(ang) * r1, py + (float)Math.Sin(ang) * r1 * 0.6f);
                }
            }
        }

        private static void DrawSleepZzz(Graphics g, float x, float y, float alpha, float phase, float scale, Color outlineColor)
        {
            for (int i = 0; i < 3; i++)
            {
                float u = (phase + i / 3.0f) % 1.0f;
                float env = MathUtil.SmoothStep(0f, 0.18f, u) * (1f - MathUtil.SmoothStep(0.70f, 1.0f, u)) * alpha;
                if (env <= 0.02f) continue;

                float zx = x + (8f + u * 12f + (float)Math.Sin(u * MathUtil.TWO_PI) * 3.0f) * scale;
                float zy = y - (2f + u * 24f) * scale;
                float sz = (6.8f + u * 5.2f) * scale;
                int a = (int)(235 * env);

                using (Font f = new Font("Segoe UI", Math.Max(6f, sz), FontStyle.Bold, GraphicsUnit.Pixel))
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddString("Z", f.FontFamily, (int)FontStyle.Bold, sz, new PointF(zx, zy), StringFormat.GenericTypographic);
                    using (Pen op = new Pen(Color.FromArgb(a, outlineColor), Math.Max(2.0f, 2.8f * scale)))
                    {
                        op.LineJoin = LineJoin.Round;
                        g.DrawPath(op, gp);
                    }
                    using (SolidBrush fb = new SolidBrush(Color.FromArgb(a, 58, 58, 56)))
                    {
                        g.FillPath(fb, gp);
                    }
                }
            }
        }

        private static void DrawMeowBubble(Graphics g, float x, float y, float env, bool loud, float boilTime, float scale)
        {
            float pop = MathUtil.EaseOutCubic(MathUtil.Clamp01(env * 1.4f));
            float s = scale * (0.65f + 0.35f * pop);
            int a = (int)(255 * MathUtil.Clamp01(env * 1.5f));
            if (a < 8) return;

            // Classic 7fps hand-drawn boiling wiggle
            int boilFrame = ((int)(boilTime * 7.0f)) % 3;
            float jx = (boilFrame == 1 ? 0.6f : (boilFrame == 2 ? -0.5f : 0f)) * s;
            float jy = (boilFrame == 1 ? -0.5f : (boilFrame == 2 ? 0.6f : 0f)) * s;

            string text = loud ? "MEOW!" : "MEOW";
            float bw = (loud ? 46f : 42f) * s;
            float bh = 18.5f * s;
            float bx = x + jx;
            float by = y - 10f * s + jy;

            using (SolidBrush fill = new SolidBrush(Color.FromArgb(a, 246, 246, 243)))
            using (Pen ink = new Pen(Color.FromArgb(a, 5, 5, 5), Math.Max(1.4f, 1.8f * s)))
            {
                // Two small comic connector dots
                float d1r = 2.0f * s;
                float d2r = 3.1f * s;
                g.FillEllipse(fill, bx - 4f * s - d1r, by + bh * 0.5f + 6.5f * s - d1r, d1r * 2f, d1r * 2f);
                g.DrawEllipse(ink, bx - 4f * s - d1r, by + bh * 0.5f + 6.5f * s - d1r, d1r * 2f, d1r * 2f);

                g.FillEllipse(fill, bx - 1.5f * s - d2r, by + bh * 0.5f + 2.0f * s - d2r, d2r * 2f, d2r * 2f);
                g.DrawEllipse(ink, bx - 1.5f * s - d2r, by + bh * 0.5f + 2.0f * s - d2r, d2r * 2f, d2r * 2f);

                // Hand-drawn slightly organic oval bubble
                RectangleF rect = new RectangleF(bx - bw * 0.5f, by - bh * 0.5f, bw, bh);
                using (GraphicsPath bp = CreateRoundedRect(rect, bh * 0.48f))
                {
                    g.FillPath(fill, bp);
                    g.DrawPath(ink, bp);
                }

                using (Font f = new Font("Segoe UI", Math.Max(6f, 9.8f * s), FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(a, 5, 5, 5)))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(text, f, tb, rect, sf);
                }
            }
        }

        private static void DrawPurrFx(Graphics g, CatSkeleton skel, float env, float phase, float ox, float oy, float scale)
        {
            float cx, cy, cd;
            MathUtil.Project(skel.MidSpine, scale, ox, oy, out cx, out cy, out cd);

            // Shivering grey purr vibration arcs on both sides of the body
            float wiggle = (float)Math.Sin(phase * MathUtil.TWO_PI * 10f) * 1.4f * scale;
            int arcAlpha = (int)(170 * env);
            using (Pen vp = new Pen(Color.FromArgb(arcAlpha, 141, 141, 141), Math.Max(1.1f, 1.35f * scale)))
            {
                vp.StartCap = LineCap.Round;
                vp.EndCap = LineCap.Round;
                for (int ring = 0; ring < 2; ring++)
                {
                    float offset = (21f + ring * 5.2f) * scale + wiggle * (ring == 0 ? 1f : -1f);
                    float h = (14f - ring * 2f) * scale;
                    g.DrawArc(vp, cx - offset - 4f * scale, cy - h * 0.5f, 8f * scale, h, 130f, 100f);
                    g.DrawArc(vp, cx + offset - 4f * scale, cy - h * 0.5f, 8f * scale, h, -50f, 100f);
                }
            }

            // Rising golden-amber hearts
            for (int i = 0; i < 4; i++)
            {
                float u = (phase * 1.4f + i * 0.25f) % 1.0f;
                float hEnv = MathUtil.SmoothStep(0f, 0.16f, u) * (1f - MathUtil.SmoothStep(0.72f, 1.0f, u)) * env;
                if (hEnv <= 0.02f) continue;

                float side = (i % 2 == 0 ? -1f : 1f);
                float hx = cx + (side * (9f + i * 3.5f) + (float)Math.Sin(u * MathUtil.TWO_PI + i) * 3.5f) * scale;
                float hy = cy - (18f + u * 26f) * scale;
                float hr = (3.4f + 1.4f * (1f - u)) * scale;
                DrawHeart(g, hx, hy, hr, hEnv);
            }
        }

        private static void DrawHeart(Graphics g, float x, float y, float r, float alpha)
        {
            int a = (int)(245 * MathUtil.Clamp01(alpha));
            using (GraphicsPath hp = new GraphicsPath())
            {
                hp.AddBezier(
                    x, y + r * 0.9f,
                    x - r * 1.4f, y + r * 0.1f,
                    x - r * 1.2f, y - r * 1.05f,
                    x, y - r * 0.3f);
                hp.AddBezier(
                    x, y - r * 0.3f,
                    x + r * 1.2f, y - r * 1.05f,
                    x + r * 1.4f, y + r * 0.1f,
                    x, y + r * 0.9f);
                hp.CloseFigure();

                using (Pen wp = new Pen(Color.FromArgb(a, 246, 246, 243), Math.Max(1.4f, r * 0.45f)))
                {
                    wp.LineJoin = LineJoin.Round;
                    g.DrawPath(wp, hp);
                }
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(a, CatCoat.DefaultAmber)))
                {
                    g.FillPath(hb, hp);
                }
            }
        }

        private static void DrawDizzyStars(Graphics g, float cx, float cy, float env, float phase, float scale)
        {
            const int count = 5;
            float rx = 18.5f * scale;
            float ry = 6.2f * scale;
            int a = (int)(250 * MathUtil.Clamp01(env));
            if (a < 8) return;

            for (int i = 0; i < count; i++)
            {
                float ang = phase + i * (MathUtil.TWO_PI / count);
                float sx = cx + (float)Math.Cos(ang) * rx;
                float sy = cy + (float)Math.Sin(ang) * ry;
                float depthScale = 0.78f + 0.28f * ((float)Math.Sin(ang) * 0.5f + 0.5f);
                float sr = 4.0f * scale * depthScale;
                DrawStar5(g, sx, sy, sr, sr * 0.44f, ang, a);
            }
        }

        private static void DrawStar5(Graphics g, float cx, float cy, float rOuter, float rInner, float rot, int alpha)
        {
            PointF[] pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0) ? rOuter : rInner;
                float ang = rot + i * (MathUtil.PI / 5f) - MathUtil.PI * 0.5f;
                pts[i] = new PointF(cx + (float)Math.Cos(ang) * r, cy + (float)Math.Sin(ang) * r);
            }
            using (Pen wp = new Pen(Color.FromArgb(alpha, 246, 246, 243), Math.Max(1.2f, rOuter * 0.42f)))
            {
                wp.LineJoin = LineJoin.Round;
                g.DrawPolygon(wp, pts);
            }
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(alpha, CatCoat.DefaultAmber)))
            {
                g.FillPolygon(sb, pts);
            }
        }

        private static void DrawBonesOverlay(Graphics g, CatSkeleton skel, float ox, float oy, float scale)
        {
            float bw = Math.Max(1.2f, 1.35f * scale);
            float jr = Math.Max(1.6f, 1.75f * scale);

            // Spine (yellow)
            DrawBoneChain(g, new Vec3[] { skel.Pelvis, skel.MidSpine, skel.Chest, skel.Neck, skel.Head }, BoneSpine, bw, jr, ox, oy, scale);
            // Ears (green)
            DrawBoneChain(g, new Vec3[] { skel.Head, skel.EarLBase, skel.EarLTip }, BoneEar, bw, jr, ox, oy, scale);
            DrawBoneChain(g, new Vec3[] { skel.Head, skel.EarRBase, skel.EarRTip }, BoneEar, bw, jr, ox, oy, scale);
            // Left legs (cyan) - full 3-segment digitigrade chain
            DrawBoneChain(g, new Vec3[] { skel.Chest, skel.ShoulderFL, skel.ElbowFL, skel.WristFL, skel.PawFL }, BoneLeft, bw, jr, ox, oy, scale);
            DrawBoneChain(g, new Vec3[] { skel.Pelvis, skel.HipBL, skel.KneeBL, skel.HockBL, skel.PawBL }, BoneLeft, bw, jr, ox, oy, scale);
            // Right legs (pink) - full 3-segment digitigrade chain
            DrawBoneChain(g, new Vec3[] { skel.Chest, skel.ShoulderFR, skel.ElbowFR, skel.WristFR, skel.PawFR }, BoneRight, bw, jr, ox, oy, scale);
            DrawBoneChain(g, new Vec3[] { skel.Pelvis, skel.HipBR, skel.KneeBR, skel.HockBR, skel.PawBR }, BoneRight, bw, jr, ox, oy, scale);
            // Tail (purple)
            DrawBoneChain(g, skel.Tail, BoneTail, bw, jr * 0.82f, ox, oy, scale);
        }

        private static void DrawBoneChain(Graphics g, Vec3[] pts, Color color, float lineW, float jointR, float ox, float oy, float scale)
        {
            PointF[] sp = new PointF[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                float x, y, d;
                MathUtil.Project(pts[i], scale, ox, oy, out x, out y, out d);
                sp[i] = new PointF(x, y);
            }
            using (Pen p = new Pen(color, lineW))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                if (sp.Length >= 2) g.DrawLines(p, sp);
            }
            using (SolidBrush white = new SolidBrush(Color.White))
            using (Pen ring = new Pen(color, Math.Max(1.0f, lineW * 0.7f)))
            {
                for (int i = 0; i < sp.Length; i++)
                {
                    g.FillEllipse(white, sp[i].X - jointR, sp[i].Y - jointR, jointR * 2f, jointR * 2f);
                    g.DrawEllipse(ring, sp[i].X - jointR, sp[i].Y - jointR, jointR * 2f, jointR * 2f);
                }
            }
        }

        // ---- 2.5D Sticker Computer Office Desk & Real Synchronized Keyboard Renderer ----

        private static void DrawDeskBackground(
            Graphics g, float ox, float oy, float scale, float presence, float leanX, bool showOutline, bool showShadow)
        {
            float p = MathUtil.EaseOutCubic(MathUtil.Clamp01(presence));
            float s = scale * (0.72f + 0.28f * p);
            int alpha = (int)(255 * MathUtil.Clamp01(presence * 1.35f));
            if (alpha < 6) return;

            // Soft diffused ambient shadow under office desk
            if (showShadow)
            {
                float srx = 112f * s;
                float sry = 22f * s;
                float scy = oy + 52f * s;
                using (GraphicsPath sp = new GraphicsPath())
                {
                    sp.AddEllipse(ox - srx, scy - sry, srx * 2f, sry * 2f);
                    using (PathGradientBrush pgb = new PathGradientBrush(sp))
                    {
                        pgb.CenterColor = Color.FromArgb((int)(46 * presence), 0, 0, 0);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, 0, 0, 0) };
                        pgb.FocusScales = new PointF(0.45f, 0.35f);
                        g.FillPath(pgb, sp);
                    }
                }
            }

            // Cute minimal ergonomic chair backrest behind the seated cat (follows swivel glide!)
            float chairCx = ox + MathUtil.Clamp(leanX * 52f, -40f, 40f) * s;
            float chairW = 40f * s;
            float chairH = 28f * s;
            RectangleF chairR = new RectangleF(chairCx - chairW * 0.5f, oy - 36f * s, chairW, chairH);
            using (GraphicsPath cp = CreateRoundedRect(chairR, 11f * s))
            {
                if (showOutline)
                {
                    using (Pen op = new Pen(Color.FromArgb(alpha, CatCoat.DefaultSticker), 6.0f * s))
                    {
                        op.LineJoin = LineJoin.Round;
                        g.DrawPath(op, cp);
                    }
                }
                using (SolidBrush cb = new SolidBrush(Color.FromArgb(alpha, 72, 70, 66)))
                using (Pen rim = new Pen(Color.FromArgb(alpha, 50, 48, 45), Math.Max(1f, 1.3f * s)))
                {
                    g.FillPath(cb, cp);
                    g.DrawPath(rim, cp);
                }
            }
        }

        private static void DrawOfficeWorkstationForeground(
            Graphics g, CatPose pose, CatSkeleton skel, CatCoat coat, KeyboardDeskState desk,
            float ox, float oy, float scale, bool showOutline)
        {
            float p = MathUtil.EaseOutCubic(MathUtil.Clamp01(pose.DeskPresence));
            float s = scale * (0.72f + 0.28f * p);
            int alpha = (int)(255 * MathUtil.Clamp01(pose.DeskPresence * 1.35f));
            if (alpha < 6) return;

            // Desk tabletop geometry in 2.5D angled trapezoid right in front of the cat
            float backHalfW = 100f * s;
            float frontHalfW = 108f * s;
            float deskBackY = oy - 13f * s;
            float deskFrontY = oy + 36f * s;
            float edgeThick = 7.5f * s;
            float legH = 14f * s;

            PointF[] deskTop = new PointF[]
            {
                new PointF(ox - backHalfW, deskBackY),
                new PointF(ox + backHalfW, deskBackY),
                new PointF(ox + frontHalfW, deskFrontY),
                new PointF(ox - frontHalfW, deskFrontY)
            };
            RectangleF deskEdge = new RectangleF(ox - frontHalfW, deskFrontY - 1f, frontHalfW * 2f, edgeThick + 1f);
            RectangleF legL = new RectangleF(ox - frontHalfW + 14f * s, deskFrontY + edgeThick - 1f, 8.5f * s, legH);
            RectangleF legR = new RectangleF(ox + frontHalfW - 22.5f * s, deskFrontY + edgeThick - 1f, 8.5f * s, legH);

            // Mini monitor (angled nicely on far-left corner so it NEVER blocks the cat's face!)
            RectangleF monBezel = new RectangleF(ox - 102f * s, oy - 50f * s, 50f * s, 33f * s);
            RectangleF monStand = new RectangleF(ox - 81f * s, oy - 18f * s, 8f * s, 9f * s);
            RectangleF monBase = new RectangleF(ox - 90f * s, oy - 10.5f * s, 26f * s, 4.5f * s);

            // Cozy coffee mug on far-right corner
            RectangleF mugRect = new RectangleF(ox + 78f * s, oy - 23f * s, 15f * s, 16f * s);

            // 1. Die-cut white sticker outline around the entire office desk + props
            if (showOutline)
            {
                float pad = CatSkeleton.OUTLINE_WIDTH * s * 2.0f;
                using (Pen wp = new Pen(Color.FromArgb(alpha, CatCoat.DefaultSticker), pad))
                using (SolidBrush wb = new SolidBrush(Color.FromArgb(alpha, CatCoat.DefaultSticker)))
                {
                    wp.LineJoin = LineJoin.Round;
                    wp.StartCap = LineCap.Round;
                    wp.EndCap = LineCap.Round;

                    g.DrawPolygon(wp, deskTop);
                    g.DrawRectangle(wp, deskEdge.X, deskEdge.Y, deskEdge.Width, deskEdge.Height);
                    g.DrawRectangle(wp, legL.X, legL.Y, legL.Width, legL.Height);
                    g.DrawRectangle(wp, legR.X, legR.Y, legR.Width, legR.Height);

                    using (GraphicsPath mp = CreateRoundedRect(monBezel, 5.5f * s)) g.DrawPath(wp, mp);
                    g.DrawRectangle(wp, monStand.X, monStand.Y, monStand.Width, monStand.Height);
                    using (GraphicsPath mup = CreateRoundedRect(mugRect, 3.5f * s)) g.DrawPath(wp, mup);
                    g.FillPolygon(wb, deskTop);
                }
            }

            // 2. Desk legs
            using (SolidBrush legBr = new SolidBrush(Color.FromArgb(alpha, 78, 74, 68)))
            {
                using (GraphicsPath lp1 = CreateRoundedRect(legL, 2.5f * s)) g.FillPath(legBr, lp1);
                using (GraphicsPath lp2 = CreateRoundedRect(legR, 2.5f * s)) g.FillPath(legBr, lp2);
            }

            // 3. Warm Studio Oak Tabletop + 3D front bevel edge
            using (LinearGradientBrush topBr = new LinearGradientBrush(
                new PointF(ox, deskBackY), new PointF(ox, deskFrontY),
                Color.FromArgb(alpha, 238, 211, 168), Color.FromArgb(alpha, 224, 190, 140)))
            using (Pen topBorder = new Pen(Color.FromArgb(alpha, 192, 155, 104), Math.Max(1f, 1.15f * s)))
            {
                g.FillPolygon(topBr, deskTop);
                g.DrawPolygon(topBorder, deskTop);
            }
            using (SolidBrush edgeBr = new SolidBrush(Color.FromArgb(alpha, 196, 158, 106)))
            using (Pen edgePen = new Pen(Color.FromArgb(alpha, 168, 130, 82), Math.Max(1f, 1.0f * s)))
            using (GraphicsPath ep = CreateRoundedRect(deskEdge, 3.0f * s))
            {
                g.FillPath(edgeBr, ep);
                g.DrawPath(edgePen, ep);
            }

            // Soft felt desk mat beneath the keyboard
            RectangleF matRect = new RectangleF(ox - 84f * s, oy - 8.5f * s, 168f * s, 41f * s);
            using (GraphicsPath mp = CreateRoundedRect(matRect, 6f * s))
            using (SolidBrush mb = new SolidBrush(Color.FromArgb((int)(135 * pose.DeskPresence), 64, 62, 58)))
            {
                g.FillPath(mb, mp);
            }

            // 4. Mini Computer Monitor (with live scrolling colorful code lines!)
            DrawMiniMonitor(g, monBezel, monStand, monBase, desk, s, alpha);

            // 5. Steaming Cozy Coffee Mug
            DrawCoffeeMug(g, mugRect, pose.BoilTime, s, alpha);

            // 6. REAL 65% MECHANICAL KEYBOARD (61 labeled keys with live depression & amber highlight!)
            float kbLeft = ox - 76f * s;
            float kbTop = oy - 6.0f * s;
            float kbW = 152f * s;
            float kbH = 36.5f * s;
            DrawRealKeyboard(g, kbLeft, kbTop, kbW, kbH, desk, s, alpha);

            // 7. SHORT PLUSH CAT PAWS SEAMLESSLY CONNECTED TO CAT SHOULDERS OVER DESK EDGE!
            float padOut = showOutline ? (CatSkeleton.OUTLINE_WIDTH * s * 0.60f) : 0f;
            float catBodyX = ox + MathUtil.Clamp(pose.TypingLeanX * 52f, -40f, 40f) * s;
            float rimY = deskBackY - 0.5f * s;

            // Screen-left paw -> firmly attached to left shoulder, reaching cleanly onto exact left-hand keycap
            float keyLx = kbLeft + (pose.TypingPawLX * 0.5f + 0.5f) * kbW;
            float keyLy = kbTop + pose.TypingPawLY * kbH;
            float pawLiftL = (1f - MathUtil.EaseOutCubic(pose.TypingTapL)) * 4.8f * s;
            float shLx = catBodyX - 9.5f * s;
            DrawForegroundTypingPaw(g, shLx, rimY, keyLx, keyLy - pawLiftL, -1f, coat, s, padOut, pose.TypingTapL, alpha);

            // Screen-right paw -> firmly attached to right shoulder, reaching cleanly onto exact right-hand keycap
            float keyRx = kbLeft + (pose.TypingPawRX * 0.5f + 0.5f) * kbW;
            float keyRy = kbTop + pose.TypingPawRY * kbH;
            float pawLiftR = (1f - MathUtil.EaseOutCubic(pose.TypingTapR)) * 4.8f * s;
            float shRx = catBodyX + 9.5f * s;
            DrawForegroundTypingPaw(g, shRx, rimY, keyRx, keyRy - pawLiftR, 1f, coat, s, padOut, pose.TypingTapR, alpha);

            // 8. Floating crisp keycap indicator pill showing the exact pressed key!
            if (desk != null && desk.LastBadgeTimer > 0.02f && !string.IsNullOrEmpty(desk.LastBadgeText))
            {
                float fade = MathUtil.Clamp01(desk.LastBadgeTimer / 0.25f);
                int ba = (int)(248 * fade * pose.DeskPresence);
                if (ba > 10)
                {
                    DrawKeyBadge(g, ox, deskFrontY + edgeThick + 12f * s, desk.LastBadgeText, s, ba);
                }
            }
        }

        private static void DrawMiniMonitor(Graphics g, RectangleF bezel, RectangleF stand, RectangleF baseR, KeyboardDeskState desk, float s, int alpha)
        {
            using (SolidBrush metal = new SolidBrush(Color.FromArgb(alpha, 82, 82, 78)))
            {
                g.FillRectangle(metal, stand);
                using (GraphicsPath bp = CreateRoundedRect(baseR, 2.2f * s)) g.FillPath(metal, bp);
            }

            using (GraphicsPath bz = CreateRoundedRect(bezel, 4.5f * s))
            using (SolidBrush frameBr = new SolidBrush(Color.FromArgb(alpha, 34, 34, 32)))
            {
                g.FillPath(frameBr, bz);
            }

            float inset = 3.0f * s;
            RectangleF screen = new RectangleF(bezel.X + inset, bezel.Y + inset, bezel.Width - inset * 2f, bezel.Height - inset * 2.4f);
            using (GraphicsPath sc = CreateRoundedRect(screen, 2.2f * s))
            using (SolidBrush scBr = new SolidBrush(Color.FromArgb(alpha, 28, 33, 40)))
            {
                g.FillPath(scBr, sc);
                GraphicsState st = g.Save();
                g.SetClip(sc, CombineMode.Intersect);

                // Live animated scrolling code lines advancing with every real keystroke!
                float scroll = (desk != null) ? desk.MonitorScrollLines : 0f;
                int lineBase = (int)Math.Floor(scroll);
                float lineFrac = scroll - lineBase;
                float lineStep = 4.2f * s;

                Color[] palette = new Color[]
                {
                    Color.FromArgb(alpha, 233, 181, 58),  // amber
                    Color.FromArgb(alpha, 125, 211, 252), // sky
                    Color.FromArgb(alpha, 110, 231, 183), // mint
                    Color.FromArgb(alpha, 214, 211, 204)  // ivory
                };

                for (int i = 0; i < 6; i++)
                {
                    int id = lineBase + i;
                    float ly = screen.Y + 3.2f * s + (i - lineFrac) * lineStep;
                    if (ly < screen.Y - 2f || ly > screen.Bottom + 2f) continue;

                    int indent = (id * 7 + 3) % 3;
                    float x0 = screen.X + (3.0f + indent * 3.8f) * s;
                    float len1 = (9.0f + ((id * 13) % 14)) * s;
                    float len2 = (5.0f + ((id * 17) % 10)) * s;

                    using (Pen p1 = new Pen(palette[id % palette.Length], Math.Max(1.2f, 1.8f * s)))
                    using (Pen p2 = new Pen(palette[(id + 2) % palette.Length], Math.Max(1.2f, 1.8f * s)))
                    {
                        p1.StartCap = LineCap.Round; p1.EndCap = LineCap.Round;
                        p2.StartCap = LineCap.Round; p2.EndCap = LineCap.Round;
                        g.DrawLine(p1, x0, ly, Math.Min(screen.Right - 3f * s, x0 + len1), ly);
                        if (x0 + len1 + 3.5f * s < screen.Right - 4f * s)
                        {
                            g.DrawLine(p2, x0 + len1 + 3.0f * s, ly, Math.Min(screen.Right - 3f * s, x0 + len1 + 3.0f * s + len2), ly);
                        }
                    }
                }
                g.Restore(st);
            }

            // Tiny glowing status LED
            using (SolidBrush led = new SolidBrush(Color.FromArgb(alpha, 74, 222, 128)))
            {
                float lr = 1.1f * s;
                g.FillEllipse(led, bezel.Right - 6.0f * s, bezel.Bottom - 2.6f * s, lr * 2f, lr * 2f);
            }
        }

        private static void DrawCoffeeMug(Graphics g, RectangleF mug, float time, float s, int alpha)
        {
            // Curved mug handle
            using (Pen hp = new Pen(Color.FromArgb(alpha, 240, 238, 232), Math.Max(1.5f, 2.2f * s)))
            {
                g.DrawArc(hp, mug.Right - 3.5f * s, mug.Y + 3.2f * s, 7.5f * s, 9.2f * s, -90f, 180f);
            }
            // Mug ceramic cylinder
            using (GraphicsPath mp = CreateRoundedRect(mug, 3.2f * s))
            using (SolidBrush mb = new SolidBrush(Color.FromArgb(alpha, 248, 247, 242)))
            using (Pen bd = new Pen(Color.FromArgb(alpha, 206, 202, 194), Math.Max(0.9f, 1.0f * s)))
            {
                g.FillPath(mb, mp);
                g.DrawPath(bd, mp);
            }
            // Signature amber stripe & coffee surface
            using (SolidBrush band = new SolidBrush(Color.FromArgb(alpha, CatCoat.DefaultAmber)))
            {
                g.FillRectangle(band, mug.X + 0.8f * s, mug.Y + 6.5f * s, mug.Width - 1.6f * s, 3.5f * s);
            }
            using (SolidBrush coffee = new SolidBrush(Color.FromArgb(alpha, 96, 62, 36)))
            {
                g.FillEllipse(coffee, mug.X + 1.5f * s, mug.Y + 0.8f * s, mug.Width - 3.0f * s, 3.8f * s);
            }
            // Gentle curling steam wisps
            using (Pen sp = new Pen(Color.FromArgb((int)(alpha * 0.45f), 255, 255, 255), Math.Max(1.0f, 1.2f * s)))
            {
                sp.StartCap = LineCap.Round;
                sp.EndCap = LineCap.Round;
                for (int i = 0; i < 2; i++)
                {
                    float sx = mug.X + (4.5f + i * 5.2f) * s;
                    float sway = (float)Math.Sin(time * 3.0f + i * 1.8f) * 1.8f * s;
                    g.DrawBezier(sp,
                        sx, mug.Y - 1.5f * s,
                        sx + sway, mug.Y - 5.5f * s,
                        sx - sway, mug.Y - 9.5f * s,
                        sx + sway * 0.5f, mug.Y - 13.0f * s);
                }
            }
        }

        private static void DrawRealKeyboard(
            Graphics g, float kbLeft, float kbTop, float kbW, float kbH,
            KeyboardDeskState desk, float s, int alpha)
        {
            // Sleek mechanical keyboard chassis with 3D depth lip
            float padX = 4.2f * s;
            float padY = 3.2f * s;
            RectangleF chassis = new RectangleF(kbLeft - padX, kbTop - padY, kbW + padX * 2f, kbH + padY * 2f + 2.5f * s);
            using (GraphicsPath cp = CreateRoundedRect(chassis, 5.0f * s))
            using (SolidBrush cb = new SolidBrush(Color.FromArgb(alpha, 38, 38, 36)))
            using (Pen rim = new Pen(Color.FromArgb(alpha, 22, 22, 20), Math.Max(1f, 1.1f * s)))
            {
                g.FillPath(cb, cp);
                g.DrawPath(rim, cp);
            }

            float cellW = kbW / KeyboardDeskState.TOTAL_COLS;
            float cellH = kbH / KeyboardDeskState.TOTAL_ROWS;
            float gap = Math.Max(0.8f, 1.15f * s);

            using (Font keyFont = new Font("Segoe UI", Math.Max(4.8f, 5.2f * s), FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font modFont = new Font("Segoe UI", Math.Max(4.2f, 4.3f * s), FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                List<DeskKeyDef> keys = KeyboardDeskState.Keys;
                for (int i = 0; i < keys.Count; i++)
                {
                    DeskKeyDef k = keys[i];
                    float glow = (desk != null && i < desk.KeyGlow.Length) ? desk.KeyGlow[i] : 0f;
                    bool held = (desk != null && i < desk.KeyHeld.Length) && desk.KeyHeld[i];

                    float x = kbLeft + k.Col * cellW + gap * 0.5f;
                    float y = kbTop + k.Row * cellH + gap * 0.5f;
                    float w = k.Width * cellW - gap;
                    float h = cellH - gap;

                    // Physical keycap depression when pressed!
                    float pressPx = (held ? 1.0f : glow * 0.85f) * 1.65f * s;
                    float skirtH = Math.Max(0.6f, 1.8f * s - pressPx * 0.7f);

                    // Golden highlight glow halo behind active key
                    if (glow > 0.05f)
                    {
                        RectangleF halo = new RectangleF(x - 1.8f * s, y - 1.5f * s, w + 3.6f * s, h + 3.0f * s);
                        using (GraphicsPath hp = CreateRoundedRect(halo, 2.6f * s))
                        using (SolidBrush hb = new SolidBrush(Color.FromArgb((int)(135 * glow * (alpha / 255f)), CatCoat.DefaultAmber)))
                        {
                            g.FillPath(hb, hp);
                        }
                    }

                    bool isMod = (k.Width >= 1.35f && k.Label != "SPACE") || k.Row == 4 && k.Label != "SPACE";
                    Color baseTop = isMod ? Color.FromArgb(216, 214, 206) : Color.FromArgb(247, 246, 242);
                    Color baseSide = isMod ? Color.FromArgb(172, 170, 162) : Color.FromArgb(204, 202, 194);
                    Color litTop = CatCoat.DefaultAmber;
                    Color litSide = Color.FromArgb(196, 140, 22);

                    Color capTop = Color.FromArgb(alpha, LerpColor(baseTop, litTop, glow));
                    Color capSide = Color.FromArgb(alpha, LerpColor(baseSide, litSide, glow));

                    // Sculpted 3D keycap skirt (bottom edge)
                    RectangleF sideRect = new RectangleF(x, y + pressPx, w, h);
                    using (GraphicsPath sp = CreateRoundedRect(sideRect, 1.8f * s))
                    using (SolidBrush sb = new SolidBrush(capSide))
                    {
                        g.FillPath(sb, sp);
                    }

                    // Sculpted keycap top face
                    RectangleF faceRect = new RectangleF(x, y + pressPx, w, Math.Max(2f, h - skirtH));
                    using (GraphicsPath fp = CreateRoundedRect(faceRect, 1.6f * s))
                    using (SolidBrush fb = new SolidBrush(capTop))
                    {
                        g.FillPath(fb, fp);
                    }

                    // Crisp keycap legend
                    if (s >= 0.55f)
                    {
                        Color txtCol = glow > 0.35f
                            ? Color.FromArgb(alpha, 12, 12, 10)
                            : Color.FromArgb(alpha, isMod ? 72 : 42, isMod ? 72 : 42, isMod ? 68 : 40);
                        Font useFont = (k.Label.Length > 2) ? modFont : keyFont;
                        using (SolidBrush tb = new SolidBrush(txtCol))
                        {
                            g.DrawString(k.Label, useFont, tb, faceRect, sf);
                        }
                    }
                }
            }
        }

        private static void DrawForegroundTypingPaw(
            Graphics g, float shoulderX, float shoulderY, float keyX, float keyY, float sideSign,
            CatCoat coat, float s, float padOut, float tapStrength, int alpha)
        {
            // Natural curved elbow bowing gently outward like a real cat resting forearms on a desk!
            float midX = (shoulderX + keyX) * 0.5f + sideSign * 4.5f * s;
            float midY = shoulderY + (keyY - shoulderY) * 0.42f - 1.5f * s;

            float rRoot = 6.0f * s;
            float rMid = 4.9f * s;
            float rPaw = 4.5f * s;

            // Tactile amber tap ring right on the keycap at strike!
            if (tapStrength > 0.12f)
            {
                float rr = (4.8f + (1f - tapStrength) * 8.5f) * s;
                int ra = (int)(185 * tapStrength * (alpha / 255f));
                using (Pen rp = new Pen(Color.FromArgb(ra, CatCoat.DefaultAmber), Math.Max(1.3f, 1.8f * s)))
                {
                    g.DrawEllipse(rp, keyX - rr, keyY - rr * 0.65f, rr * 2f, rr * 1.3f);
                }
            }

            // Soft shadow right beneath paw on keyboard
            using (SolidBrush psh = new SolidBrush(Color.FromArgb((int)(52 * (alpha / 255f)), 0, 0, 0)))
            {
                g.FillEllipse(psh, keyX - rPaw * 0.9f, keyY + 2.2f * s, rPaw * 1.8f, rPaw * 0.9f);
            }

            // Die-cut white sticker outline ONLY below the desk rim so the shoulder blends organically into the cat's chest!
            if (padOut > 0.2f)
            {
                GraphicsState st = g.Save();
                g.SetClip(new RectangleF(-10000f, shoulderY + 1.2f * s, 20000f, 10000f), CombineMode.Intersect);
                using (SolidBrush ob = new SolidBrush(Color.FromArgb(alpha, coat.Sticker)))
                {
                    DrawTaperedCapsule(g, ob, shoulderX, shoulderY, rRoot + padOut, midX, midY, rMid + padOut);
                    DrawTaperedCapsule(g, ob, midX, midY, rMid + padOut, keyX, keyY, rPaw + padOut);
                    FillCircle(g, ob, keyX, keyY, rPaw + padOut);
                }
                g.Restore(st);
            }

            // Plush fur forepaw seamlessly connected from shoulder -> elbow -> rounded tapping paw
            using (SolidBrush fb = new SolidBrush(Color.FromArgb(alpha, coat.Fur)))
            {
                DrawTaperedCapsule(g, fb, shoulderX, shoulderY, rRoot, midX, midY, rMid);
                DrawTaperedCapsule(g, fb, midX, midY, rMid, keyX, keyY, rPaw);
                FillCircle(g, fb, keyX, keyY, rPaw);
            }

            if (coat.HasWhitePaws)
            {
                using (SolidBrush wb = new SolidBrush(Color.FromArgb(alpha, 248, 248, 245)))
                {
                    FillCircle(g, wb, keyX, keyY + 0.3f * s, rPaw * 0.92f);
                }
            }
            else if (coat.Stripe.HasValue)
            {
                using (Pen sp = new Pen(Color.FromArgb(alpha, coat.Stripe.Value), Math.Max(1.0f, 1.5f * s)))
                {
                    sp.StartCap = LineCap.Round;
                    sp.EndCap = LineCap.Round;
                    g.DrawLine(sp, midX - 2.6f * s, midY, midX + 2.6f * s, midY);
                }
            }

            // Tiny cute subtle toe-divider lines at the rounded paw tip!
            using (Pen tp = new Pen(Color.FromArgb((int)(120 * (alpha / 255f)), coat.Rim), Math.Max(0.8f, 0.95f * s)))
            {
                tp.StartCap = LineCap.Round;
                tp.EndCap = LineCap.Round;
                g.DrawLine(tp, keyX - 1.5f * s, keyY + 1.2f * s, keyX - 1.5f * s, keyY + 3.2f * s);
                g.DrawLine(tp, keyX + 1.5f * s, keyY + 1.2f * s, keyX + 1.5f * s, keyY + 3.2f * s);
            }
        }

        private static void DrawKeyBadge(Graphics g, float cx, float cy, string label, float s, int alpha)
        {
            using (Font f = new Font("Segoe UI", Math.Max(9f, 10.5f * s), FontStyle.Bold, GraphicsUnit.Pixel))
            {
                SizeF sz = g.MeasureString(label, f);
                float bw = Math.Max(26f * s, sz.Width + 14f * s);
                float bh = 18.5f * s;
                RectangleF r = new RectangleF(cx - bw * 0.5f, cy - bh * 0.5f, bw, bh);

                using (GraphicsPath gp = CreateRoundedRect(r, bh * 0.45f))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(alpha, 24, 24, 22)))
                using (Pen bd = new Pen(Color.FromArgb(alpha, CatCoat.DefaultAmber), Math.Max(1.2f, 1.5f * s)))
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(alpha, 252, 246, 228)))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.FillPath(bg, gp);
                    g.DrawPath(bd, gp);
                    g.DrawString(label, f, tb, r, sf);
                }
            }
        }

        // Floating warm greeting / care reminder speech bubble above the cat (supports multi-line Chinese text!)
        public static void DrawGreetingBubble(
            Graphics g, float anchorX, float anchorY, string text,
            float remainingSec, float maxSec, float scale, float maxSurfaceW)
        {
            if (string.IsNullOrEmpty(text) || remainingSec <= 0.01f) return;

            float elapsed = Math.Max(0f, maxSec - remainingSec);
            float fadeIn = MathUtil.Clamp01(elapsed / 0.22f);
            float fadeOut = MathUtil.Clamp01(remainingSec / 0.45f);
            float env = Math.Min(fadeIn, fadeOut);
            int alpha = (int)(248 * env);
            if (alpha < 8) return;

            float s = MathUtil.Clamp(scale, 0.85f, 1.45f);
            float popOffset = (1f - MathUtil.EaseOutCubic(fadeIn)) * 10f * s;
            float maxTextW = Math.Min(230f * s, Math.Max(140f, maxSurfaceW - 44f));

            using (Font f = new Font("Microsoft YaHei UI", Math.Max(11f, 12.2f * s), FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                SizeF measured = g.MeasureString(text, f, (int)Math.Ceiling(maxTextW));
                float padX = 14f * s;
                float padY = 9f * s;
                float bw = Math.Max(78f * s, Math.Min(maxTextW + padX * 2f, measured.Width + padX * 2f));
                float bh = Math.Max(30f * s, measured.Height + padY * 2f);

                float bx = anchorX - bw * 0.5f;
                if (maxSurfaceW > 40f)
                {
                    bx = MathUtil.Clamp(bx, 10f, Math.Max(10f, maxSurfaceW - bw - 10f));
                }
                float by = Math.Max(8f, anchorY - bh - 14f * s + popOffset);
                RectangleF rect = new RectangleF(bx, by, bw, bh);

                // Soft shadow beneath bubble
                RectangleF shR = new RectangleF(rect.X, rect.Y + 2.5f * s, rect.Width, rect.Height);
                using (GraphicsPath shp = CreateRoundedRect(shR, 14f * s))
                using (SolidBrush shb = new SolidBrush(Color.FromArgb((int)(34 * env), 0, 0, 0)))
                {
                    g.FillPath(shb, shp);
                }

                // Two cute connector dots rising toward bubble
                float dotX = MathUtil.Clamp(anchorX, rect.Left + 18f * s, rect.Right - 18f * s);
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(alpha, 250, 250, 248)))
                using (Pen border = new Pen(Color.FromArgb(alpha, 233, 181, 58), Math.Max(1.5f, 1.8f * s)))
                {
                    float r1 = 2.4f * s;
                    float r2 = 3.8f * s;
                    g.FillEllipse(fill, dotX - r1, rect.Bottom + 7.5f * s - r1, r1 * 2f, r1 * 2f);
                    g.DrawEllipse(border, dotX - r1, rect.Bottom + 7.5f * s - r1, r1 * 2f, r1 * 2f);
                    g.FillEllipse(fill, dotX - r2, rect.Bottom + 2.2f * s - r2, r2 * 2f, r2 * 2f);
                    g.DrawEllipse(border, dotX - r2, rect.Bottom + 2.2f * s - r2, r2 * 2f, r2 * 2f);

                    using (GraphicsPath bp = CreateRoundedRect(rect, 14f * s))
                    {
                        g.FillPath(fill, bp);
                        g.DrawPath(border, bp);
                    }
                }

                // Crisp readable greeting text
                RectangleF textRect = new RectangleF(rect.X + padX * 0.65f, rect.Y + padY * 0.45f, rect.Width - padX * 1.3f, rect.Height - padY * 0.9f);
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(alpha, 24, 24, 22)))
                {
                    g.DrawString(text, f, tb, textRect, sf);
                }
            }
        }

        // Render interactive amber yarn ball (for Playground)
        public static void RenderYarnBall(Graphics g, float cx, float cy, float r, float angleRad, PointF[] tailPts)
        {
            ConfigureGraphics(g);
            float pad = Math.Max(2.5f, r * 0.16f);

            // Ground shadow
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(38, 0, 0, 0)))
            {
                g.FillEllipse(sb, cx - r * 1.05f, cy + r * 0.62f, r * 2.1f, r * 0.62f);
            }

            // Sticker outline for trailing yarn string + ball
            if (tailPts != null && tailPts.Length >= 2)
            {
                using (Pen tpOut = new Pen(CatCoat.DefaultSticker, 3.2f + pad * 1.4f))
                {
                    tpOut.StartCap = LineCap.Round;
                    tpOut.EndCap = LineCap.Round;
                    tpOut.LineJoin = LineJoin.Round;
                    g.DrawCurve(tpOut, tailPts, 0.5f);
                }
            }
            using (SolidBrush sbOut = new SolidBrush(CatCoat.DefaultSticker))
            {
                FillCircle(g, sbOut, cx, cy, r + pad);
            }

            // Trailing amber yarn string
            if (tailPts != null && tailPts.Length >= 2)
            {
                using (Pen tp = new Pen(CatCoat.DefaultAmber, 3.2f))
                {
                    tp.StartCap = LineCap.Round;
                    tp.EndCap = LineCap.Round;
                    tp.LineJoin = LineJoin.Round;
                    g.DrawCurve(tp, tailPts, 0.5f);
                }
            }

            // Yarn sphere body
            using (GraphicsPath ballPath = new GraphicsPath())
            {
                ballPath.AddEllipse(cx - r, cy - r, r * 2f, r * 2f);
                using (SolidBrush bb = new SolidBrush(CatCoat.DefaultAmber))
                {
                    g.FillPath(bb, ballPath);
                }

                // Wrapped thread ridges clipped inside sphere
                GraphicsState st = g.Save();
                g.SetClip(ballPath, CombineMode.Intersect);
                g.TranslateTransform(cx, cy);
                g.RotateTransform(angleRad * 180f / MathUtil.PI);

                using (Pen thread = new Pen(Color.FromArgb(185, 135, 23), Math.Max(1.2f, r * 0.085f)))
                {
                    for (int band = 0; band < 3; band++)
                    {
                        g.RotateTransform(52f);
                        for (int i = -2; i <= 2; i++)
                        {
                            float offset = i * r * 0.34f;
                            g.DrawArc(thread, -r * 1.15f, offset - r * 0.55f, r * 2.3f, r * 1.1f, 18f, 144f);
                        }
                    }
                }
                g.Restore(st);

                using (Pen rim = new Pen(Color.FromArgb(185, 135, 23), Math.Max(1.0f, r * 0.07f)))
                {
                    g.DrawPath(rim, ballPath);
                }
            }
        }

        // Render miniature crisp cat-head badge for System Tray, App Icon & Coat Picker buttons
        public static Bitmap RenderCatHeadBitmap(CatCoat coat, int size, bool withStickerRing)
        {
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                ConfigureGraphics(g);
                g.Clear(Color.Transparent);

                float s = size / 64f;
                float cx = size * 0.5f;
                float cy = size * 0.57f;
                float rx = 20f * s;
                float ry = 17.5f * s;

                using (GraphicsPath headPath = new GraphicsPath())
                {
                    headPath.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                    PointF[] earL = new PointF[]
                    {
                        new PointF(cx - 18f * s, cy - 4f * s),
                        new PointF(cx - 14f * s, cy - 30f * s),
                        new PointF(cx - 2f * s,  cy - 14f * s)
                    };
                    PointF[] earR = new PointF[]
                    {
                        new PointF(cx + 18f * s, cy - 4f * s),
                        new PointF(cx + 14f * s, cy - 30f * s),
                        new PointF(cx + 2f * s,  cy - 14f * s)
                    };

                    if (withStickerRing)
                    {
                        using (Pen op = new Pen(coat.Sticker, 6.2f * s))
                        {
                            op.LineJoin = LineJoin.Round;
                            g.DrawPolygon(op, earL);
                            g.DrawPolygon(op, earR);
                            g.DrawPath(op, headPath);
                        }
                    }

                    using (SolidBrush fb = new SolidBrush(coat.Fur))
                    {
                        g.FillPolygon(fb, earL);
                        g.FillPolygon(fb, earR);
                        g.FillPath(fb, headPath);
                    }

                    // Stripes for tabby badges
                    if (coat.Stripe.HasValue)
                    {
                        using (Pen sp = new Pen(coat.Stripe.Value, 2.4f * s))
                        {
                            sp.StartCap = LineCap.Round;
                            sp.EndCap = LineCap.Round;
                            g.DrawLine(sp, cx, cy - 16f * s, cx, cy - 9f * s);
                            g.DrawLine(sp, cx - 5.5f * s, cy - 15f * s, cx - 4.2f * s, cy - 9.5f * s);
                            g.DrawLine(sp, cx + 5.5f * s, cy - 15f * s, cx + 4.2f * s, cy - 9.5f * s);
                        }
                    }

                    // Iconic eyes
                    float erx = 4.6f * s;
                    float ery = 5.4f * s;
                    float exOff = 7.4f * s;
                    float ey = cy + 0.8f * s;
                    using (SolidBrush eb = new SolidBrush(coat.Eye))
                    {
                        g.FillEllipse(eb, cx - exOff - erx, ey - ery, erx * 2f, ery * 2f);
                        g.FillEllipse(eb, cx + exOff - erx, ey - ery, erx * 2f, ery * 2f);
                    }
                    if (coat.Pupil.HasValue)
                    {
                        float prx = erx * 0.60f;
                        float pry = ery * 0.65f;
                        using (SolidBrush pb = new SolidBrush(coat.Pupil.Value))
                        {
                            g.FillEllipse(pb, cx - exOff - prx, ey - pry, prx * 2f, pry * 2f);
                            g.FillEllipse(pb, cx + exOff - prx, ey - pry, prx * 2f, pry * 2f);
                        }
                    }
                }
            }
            return bmp;
        }

        // ---- Geometry helpers ----

        private static void ComputeSkullEllipse(CatSkeleton skel, float scale, out float rx, out float ry, out float rotDeg)
        {
            // Project HeadForward and HeadUp axes to estimate 2D skull ellipse width/height and tilt
            float fx = skel.HeadForward.X;
            float fy = skel.HeadForward.Z * MathUtil.SIN_ELEV - skel.HeadForward.Y * MathUtil.COS_ELEV;
            float ux = skel.HeadUp.X;
            float uy = skel.HeadUp.Z * MathUtil.SIN_ELEV - skel.HeadUp.Y * MathUtil.COS_ELEV;

            float fwdHoriz = (float)Math.Sqrt(fx * fx + fy * fy);
            rx = MathUtil.Lerp(CatSkeleton.SKULL_RZ, CatSkeleton.SKULL_RX, MathUtil.Clamp01(fwdHoriz)) * scale;
            ry = CatSkeleton.SKULL_RY * scale;
            rotDeg = (float)(Math.Atan2(ux, -uy) * 180.0 / Math.PI);
        }

        private static GraphicsPath CreateRotatedEllipsePath(float cx, float cy, float rx, float ry, float rotDeg)
        {
            GraphicsPath gp = new GraphicsPath();
            gp.AddEllipse(-rx, -ry, rx * 2f, ry * 2f);
            using (Matrix m = new Matrix())
            {
                m.Translate(cx, cy);
                m.Rotate(rotDeg);
                gp.Transform(m);
            }
            return gp;
        }

        private static void DrawRotatedEllipse(Graphics g, Brush br, float cx, float cy, float rx, float ry, float rotDeg)
        {
            using (GraphicsPath gp = CreateRotatedEllipsePath(cx, cy, rx, ry, rotDeg))
            {
                g.FillPath(br, gp);
            }
        }

        private static GraphicsPath BuildTorsoPath(
            float px, float py, float pelR,
            float mx, float my, float midR,
            float cx, float cy, float chR,
            float hx, float hy, float neckR)
        {
            GraphicsPath gp = new GraphicsPath(FillMode.Winding);
            AddCapsuleToPath(gp, px, py, mx, my, midR);
            AddCapsuleToPath(gp, mx, my, cx, cy, midR);
            AddCapsuleToPath(gp, cx, cy, hx, hy, neckR);
            gp.AddEllipse(px - pelR, py - pelR, pelR * 2f, pelR * 2f);
            gp.AddEllipse(cx - chR, cy - chR, chR * 2f, chR * 2f);
            return gp;
        }

        private static void DrawLegOutline(
            Graphics g, Brush br, Vec3 root, Vec3 mid, Vec3 ankle, Vec3 paw,
            bool isFront, float ox, float oy, float scale, float pad)
        {
            float x0, y0, d0, x1, y1, d1, x2, y2, d2, x3, y3, d3;
            MathUtil.Project(root, scale, ox, oy, out x0, out y0, out d0);
            MathUtil.Project(mid, scale, ox, oy, out x1, out y1, out d1);
            MathUtil.Project(ankle, scale, ox, oy, out x2, out y2, out d2);
            MathUtil.Project(paw, scale, ox, oy, out x3, out y3, out d3);

            float rRoot = (isFront ? 6.2f : 7.6f) * scale + pad;
            float rMid = (isFront ? 4.4f : 5.0f) * scale + pad;
            float rAnkle = (isFront ? 3.4f : 3.3f) * scale + pad;
            float rPaw = (isFront ? 3.5f : 3.4f) * scale + pad;

            DrawTaperedCapsule(g, br, x0, y0, rRoot, x1, y1, rMid);
            DrawTaperedCapsule(g, br, x1, y1, rMid, x2, y2, rAnkle);
            DrawTaperedCapsule(g, br, x2, y2, rAnkle, x3, y3, rPaw);
            FillCircle(g, br, x3, y3, rPaw);
        }

        private static void DrawEarShape(
            Graphics g, Brush br, Vec3 earBase, Vec3 tip, Vec3 outer, Vec3 inner,
            float ox, float oy, float scale, float pad, Color strokeColor)
        {
            float tx, ty, td, ox2, oy2, od, ix, iy, id;
            MathUtil.Project(tip, scale, ox, oy, out tx, out ty, out td);
            MathUtil.Project(outer, scale, ox, oy, out ox2, out oy2, out od);
            MathUtil.Project(inner, scale, ox, oy, out ix, out iy, out id);

            PointF[] tri = new PointF[] { new PointF(ox2, oy2), new PointF(tx, ty), new PointF(ix, iy) };
            g.FillPolygon(br, tri);
            float roundW = Math.Max(1.5f, 2.4f * scale) + pad * 2f;
            using (Pen rp = new Pen(strokeColor, roundW))
            {
                rp.LineJoin = LineJoin.Round;
                rp.StartCap = LineCap.Round;
                rp.EndCap = LineCap.Round;
                g.DrawPolygon(rp, tri);
            }
        }

        private static void FillCircle(Graphics g, Brush br, float cx, float cy, float r)
        {
            if (r <= 0.1f) return;
            g.FillEllipse(br, cx - r, cy - r, r * 2f, r * 2f);
        }

        private static void DrawCapsule(Graphics g, Brush br, float x0, float y0, float x1, float y1, float r)
        {
            using (GraphicsPath gp = new GraphicsPath())
            {
                AddCapsuleToPath(gp, x0, y0, x1, y1, r);
                g.FillPath(br, gp);
            }
        }

        private static void AddCapsuleToPath(GraphicsPath gp, float x0, float y0, float x1, float y1, float r)
        {
            float dx = x1 - x0;
            float dy = y1 - y0;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            gp.AddEllipse(x0 - r, y0 - r, r * 2f, r * 2f);
            gp.AddEllipse(x1 - r, y1 - r, r * 2f, r * 2f);
            if (len > 0.25f)
            {
                float nx = -dy / len * r;
                float ny = dx / len * r;
                // Clockwise in screen Y-down coordinates (matches GDI+ AddEllipse winding so FillMode.Winding never cancels!)
                PointF[] quad = new PointF[]
                {
                    new PointF(x0 - nx, y0 - ny),
                    new PointF(x1 - nx, y1 - ny),
                    new PointF(x1 + nx, y1 + ny),
                    new PointF(x0 + nx, y0 + ny)
                };
                gp.AddPolygon(quad);
            }
        }

        private static void DrawTaperedCapsule(Graphics g, Brush br, float x0, float y0, float r0, float x1, float y1, float r1)
        {
            float dx = x1 - x0;
            float dy = y1 - y0;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            FillCircle(g, br, x0, y0, r0);
            FillCircle(g, br, x1, y1, r1);
            if (len > 0.2f)
            {
                float nx = -dy / len;
                float ny = dx / len;
                PointF[] quad = new PointF[]
                {
                    new PointF(x0 + nx * r0, y0 + ny * r0),
                    new PointF(x1 + nx * r1, y1 + ny * r1),
                    new PointF(x1 - nx * r1, y1 - ny * r1),
                    new PointF(x0 - nx * r0, y0 - ny * r0)
                };
                g.FillPolygon(br, quad);
            }
        }

        public static GraphicsPath CreateRoundedRect(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            GraphicsPath gp = new GraphicsPath();
            if (d <= 0.5f)
            {
                gp.AddRectangle(r);
                return gp;
            }
            gp.AddArc(r.Left, r.Top, d, d, 180f, 90f);
            gp.AddArc(r.Right - d, r.Top, d, d, 270f, 90f);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
            gp.AddArc(r.Left, r.Bottom - d, d, d, 90f, 90f);
            gp.CloseFigure();
            return gp;
        }

        private static Color LerpColor(Color a, Color b, float t)
        {
            t = MathUtil.Clamp01(t);
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }
}
