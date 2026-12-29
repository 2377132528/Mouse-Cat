using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CatCursor
{
    // Interactive Cat Raising Living Room (with bespoke care animations!) + Intimacy Exchange & Cat Shop
    public class CatCareControl : Control
    {
        private struct CareBtn
        {
            public CareActionType Action;
            public string Title;
            public ShopItemId? ItemId;
            public RectangleF Rect;
        }

        private struct ShopRow
        {
            public ShopItemDef Def;
            public RectangleF RowRect;
            public RectangleF BuyBtnRect;
        }

        private struct Particle
        {
            public float X, Y, Vx, Vy, Size, Life, MaxLife;
            public Color Col;
            public int Kind; // 0=crumb/fur, 1=heart, 2=sparkle, 3=bubble
        }

        private readonly AppSettings _settings;
        private readonly AudioEngine _audio;
        private readonly CompanionManager _companion;
        private readonly float _dpi;
        private readonly CatSkeleton _skel = new CatSkeleton();
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly Timer _timer;
        private readonly Random _rng = new Random();
        private readonly List<Particle> _particles = new List<Particle>(48);

        private CatCoat _coat;
        private double _lastSec;

        // Active animated care sequence
        private CareActionType _activeCare = CareActionType.None;
        private float _careTime = 0f;
        private float _careDuration = 3.2f;
        private float _ribbonTimer = 0f; // Cute post-haircut ear bow!
        private float _particleEmitAccum = 0f;

        // Room speech bubble & bottom toast
        private string _roomSpeech = "";
        private float _roomSpeechTimer = 0f;
        private float _roomSpeechMax = 4.5f;
        private string _toastText = "";
        private bool _toastError = false;
        private float _toastTimer = 0f;

        // Interactive layout hitboxes
        private RectangleF _leftStageRect;
        private RectangleF _statusCardRect;
        private RectangleF _shopCardRect;
        private RectangleF _exchangeBtnRect;
        private RectangleF _checkInBtnRect;
        private RectangleF _catHitRect;
        private readonly CareBtn[] _careButtons;
        private readonly ShopRow[] _shopRows;

        private int _hoverCareIdx = -1;
        private int _hoverShopIdx = -1;
        private bool _hoverExchange;
        private bool _hoverCheckIn;

        public event Action StateMutated;

        public CatCareControl(AppSettings settings, AudioEngine audio, CompanionManager companion, float dpiScale)
        {
            _settings = settings;
            _audio = audio;
            _companion = companion;
            _dpi = dpiScale;
            _coat = settings.CreateActiveCoat();

            _careButtons = new CareBtn[]
            {
                new CareBtn { Action = CareActionType.FeedFood,     Title = "喂猫粮",   ItemId = ShopItemId.CatFood },
                new CareBtn { Action = CareActionType.FeedCan,      Title = "喂罐头",   ItemId = ShopItemId.CatCan },
                new CareBtn { Action = CareActionType.ScoopLitter,  Title = "铲屎",     ItemId = ShopItemId.LitterKit },
                new CareBtn { Action = CareActionType.GroomHaircut, Title = "理发美容", ItemId = ShopItemId.Clipper },
                new CareBtn { Action = CareActionType.BeautySpa,    Title = "精油SPA",  ItemId = ShopItemId.SpaKit },
                new CareBtn { Action = CareActionType.PetCat,       Title = "摸摸头",   ItemId = null }
            };

            _shopRows = new ShopRow[CompanionManager.ShopItems.Count];
            for (int i = 0; i < CompanionManager.ShopItems.Count; i++)
            {
                _shopRows[i] = new ShopRow { Def = CompanionManager.ShopItems[i] };
            }

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.GradBottom;

            _clock.Start();
            _lastSec = _clock.Elapsed.TotalSeconds;
            _timer = new Timer();
            _timer.Interval = 16;
            _timer.Tick += OnTick;
            _timer.Start();
        }

        public void SyncSettings()
        {
            _coat = _settings.CreateActiveCoat();
            Invalidate();
        }

        private float S(float px) { return px * _dpi; }

        private void ComputeLayout()
        {
            float pad = S(22);
            float gap = S(18);
            float shopW = Math.Min(S(435), Math.Max(S(360), Width * 0.40f));
            float leftW = Math.Max(S(400), Width - pad * 2f - gap - shopW);
            float h = Math.Max(S(460), Height - pad * 2f);

            // Left Top Status Bar Card
            float statusH = S(96);
            _statusCardRect = new RectangleF(pad, pad - S(4), leftW, statusH);

            // Left Living Room Stage (above 6 care action buttons)
            float dockH = S(72);
            float stageTop = _statusCardRect.Bottom + S(12);
            float stageH = Math.Max(S(240), Height - pad - dockH - S(12) - stageTop);
            _leftStageRect = new RectangleF(pad, stageTop, leftW, stageH);
            _catHitRect = new RectangleF(_leftStageRect.X + _leftStageRect.Width * 0.5f - S(65), _leftStageRect.Y + _leftStageRect.Height * 0.52f - S(65), S(130), S(125));

            // 6 Bottom Care Action Buttons
            float btnGap = S(8);
            float btnW = (leftW - btnGap * (_careButtons.Length - 1)) / _careButtons.Length;
            float dockY = _leftStageRect.Bottom + S(12);
            for (int i = 0; i < _careButtons.Length; i++)
            {
                _careButtons[i].Rect = new RectangleF(pad + i * (btnW + btnGap), dockY, btnW, dockH);
            }

            // Right Cat Shop & Exchange Card
            float shopX = pad + leftW + gap;
            _shopCardRect = new RectangleF(shopX, pad - S(4), shopW, h + S(4));

            float innerX = _shopCardRect.X + S(20);
            float innerW = _shopCardRect.Width - S(40);
            float exY = _shopCardRect.Y + S(96);
            float exBtnW = (innerW - S(10)) * 0.54f;
            float ckBtnW = innerW - S(10) - exBtnW;
            _exchangeBtnRect = new RectangleF(innerX, exY, exBtnW, S(34));
            _checkInBtnRect = new RectangleF(innerX + exBtnW + S(10), exY, ckBtnW, S(34));

            // 5 Shop Item Rows
            float listTop = _shopCardRect.Y + S(156);
            float availListH = Math.Max(S(260), _shopCardRect.Bottom - listTop - S(46));
            float rowGap = S(8);
            float rowH = Math.Min(S(74), (availListH - rowGap * (_shopRows.Length - 1)) / _shopRows.Length);
            float buyW = S(78);
            float buyH = S(30);

            for (int i = 0; i < _shopRows.Length; i++)
            {
                float ry = listTop + i * (rowH + rowGap);
                _shopRows[i].RowRect = new RectangleF(innerX, ry, innerW, rowH);
                _shopRows[i].BuyBtnRect = new RectangleF(innerX + innerW - buyW - S(10), ry + (rowH - buyH) * 0.5f, buyW, buyH);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            ComputeLayout();
            int prevCare = _hoverCareIdx;
            int prevShop = _hoverShopIdx;
            bool prevEx = _hoverExchange;
            bool prevCk = _hoverCheckIn;

            _hoverCareIdx = -1;
            for (int i = 0; i < _careButtons.Length; i++)
            {
                if (_careButtons[i].Rect.Contains(e.X, e.Y)) { _hoverCareIdx = i; break; }
            }
            _hoverShopIdx = -1;
            for (int i = 0; i < _shopRows.Length; i++)
            {
                if (_shopRows[i].BuyBtnRect.Contains(e.X, e.Y)) { _hoverShopIdx = i; break; }
            }
            _hoverExchange = _exchangeBtnRect.Contains(e.X, e.Y);
            _hoverCheckIn = _checkInBtnRect.Contains(e.X, e.Y);

            bool anyHand = (_hoverCareIdx >= 0 || _hoverShopIdx >= 0 || _hoverExchange || _hoverCheckIn || _catHitRect.Contains(e.X, e.Y));
            Cursor = anyHand ? Cursors.Hand : Cursors.Default;

            if (prevCare != _hoverCareIdx || prevShop != _hoverShopIdx || prevEx != _hoverExchange || prevCk != _hoverCheckIn)
            {
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverCareIdx = -1;
            _hoverShopIdx = -1;
            _hoverExchange = false;
            _hoverCheckIn = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            ComputeLayout();

            // 1. Exchange Intimacy -> Coins
            if (_exchangeBtnRect.Contains(e.X, e.Y))
            {
                string fb;
                bool ok = _companion.TryExchangeIntimacyForCoins(out fb);
                ShowToast(fb, !ok);
                if (ok)
                {
                    _audio.PlayEvent(CatSoundEvent.Drop);
                    SpawnBurst(_leftStageRect.X + _leftStageRect.Width * 0.5f, _leftStageRect.Y + _leftStageRect.Height * 0.48f, 10, 2, UiTheme.Amber);
                    if (StateMutated != null) StateMutated();
                }
                return;
            }

            // 2. Daily Check-in
            if (_checkInBtnRect.Contains(e.X, e.Y))
            {
                string fb;
                bool ok = _companion.TryDailyCheckIn(out fb);
                ShowToast(fb, !ok);
                if (ok)
                {
                    _audio.PlayEvent(CatSoundEvent.MeowLoud);
                    ShowRoomSpeech("签到领到喵币啦！谢谢 " + _companion.Owner + " 每天来看本喵~", 4.5f);
                    SpawnBurst(_leftStageRect.X + _leftStageRect.Width * 0.5f, _leftStageRect.Y + _leftStageRect.Height * 0.45f, 12, 1, UiTheme.Amber);
                    if (StateMutated != null) StateMutated();
                }
                return;
            }

            // 3. Shop Buy buttons
            for (int i = 0; i < _shopRows.Length; i++)
            {
                if (_shopRows[i].BuyBtnRect.Contains(e.X, e.Y))
                {
                    string fb;
                    bool ok = _companion.TryBuyItem(_shopRows[i].Def.Id, out fb);
                    ShowToast(fb, !ok);
                    if (ok)
                    {
                        _audio.PlayEvent(CatSoundEvent.Pat);
                        if (StateMutated != null) StateMutated();
                    }
                    return;
                }
            }

            // 4. Care Action buttons
            for (int i = 0; i < _careButtons.Length; i++)
            {
                if (_careButtons[i].Rect.Contains(e.X, e.Y))
                {
                    TriggerCareAction(_careButtons[i].Action);
                    return;
                }
            }

            // 5. Direct click on cat -> Pet!
            if (_catHitRect.Contains(e.X, e.Y))
            {
                TriggerCareAction(CareActionType.PetCat);
            }
        }

        private void TriggerCareAction(CareActionType action)
        {
            string fb, catLine;
            bool ok = _companion.TryPerformCare(action, out fb, out catLine);
            ShowToast(fb, !ok);
            ShowRoomSpeech(catLine, 4.6f);

            if (!ok)
            {
                _audio.PlayEvent(CatSoundEvent.MeowSoft);
                return;
            }

            _activeCare = action;
            _careTime = 0f;
            _careDuration = (action == CareActionType.PetCat) ? 2.2f : 3.4f;
            if (action == CareActionType.GroomHaircut) _ribbonTimer = 14.0f;

            if (action == CareActionType.FeedFood || action == CareActionType.FeedCan)
            {
                _audio.PlayEvent(CatSoundEvent.MeowLoud);
            }
            else if (action == CareActionType.ScoopLitter || action == CareActionType.GroomHaircut)
            {
                _audio.PlayEvent(CatSoundEvent.Rub);
            }
            else if (action == CareActionType.BeautySpa || action == CareActionType.PetCat)
            {
                _audio.PlayEvent(CatSoundEvent.MeowSoft);
            }

            if (StateMutated != null) StateMutated();
            Invalidate();
        }

        private void ShowRoomSpeech(string text, float dur)
        {
            _roomSpeech = text;
            _roomSpeechTimer = dur;
            _roomSpeechMax = dur;
        }

        private void ShowToast(string text, bool isError)
        {
            _toastText = text;
            _toastError = isError;
            _toastTimer = 3.8f;
        }

        private void SpawnBurst(float cx, float cy, int count, int kind, Color col)
        {
            for (int i = 0; i < count; i++)
            {
                double ang = _rng.NextDouble() * Math.PI * 2.0;
                float spd = (28f + (float)_rng.NextDouble() * 56f) * _dpi;
                _particles.Add(new Particle
                {
                    X = cx + ((float)_rng.NextDouble() - 0.5f) * S(24),
                    Y = cy + ((float)_rng.NextDouble() - 0.5f) * S(18),
                    Vx = (float)Math.Cos(ang) * spd,
                    Vy = (float)Math.Sin(ang) * spd - S(36),
                    Size = (3.5f + (float)_rng.NextDouble() * 4.5f) * _dpi,
                    Life = 0f,
                    MaxLife = 0.85f + (float)_rng.NextDouble() * 0.7f,
                    Col = col,
                    Kind = kind
                });
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!Visible) return;
            double now = _clock.Elapsed.TotalSeconds;
            float dt = MathUtil.Clamp((float)(now - _lastSec), 0.001f, 0.05f);
            _lastSec = now;

            if (_roomSpeechTimer > 0f) _roomSpeechTimer = Math.Max(0f, _roomSpeechTimer - dt);
            if (_toastTimer > 0f) _toastTimer = Math.Max(0f, _toastTimer - dt);
            if (_ribbonTimer > 0f) _ribbonTimer = Math.Max(0f, _ribbonTimer - dt);

            if (_activeCare != CareActionType.None)
            {
                _careTime += dt;
                EmitActionParticles(dt);
                if (_careTime >= _careDuration)
                {
                    _activeCare = CareActionType.None;
                    _careTime = 0f;
                }
            }

            // Update particles
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle p = _particles[i];
                p.Life += dt;
                if (p.Life >= p.MaxLife)
                {
                    _particles.RemoveAt(i);
                    continue;
                }
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                if (p.Kind == 0) p.Vy += S(95) * dt;      // crumbs/fur fall gently
                else if (p.Kind == 3) p.Vy -= S(18) * dt; // soap bubbles float up
                else p.Vy -= S(12) * dt;                  // hearts/sparkles drift up
                _particles[i] = p;
            }

            Invalidate();
        }

        private void EmitActionParticles(float dt)
        {
            _particleEmitAccum += dt;
            if (_particleEmitAccum < 0.14f) return;
            _particleEmitAccum = 0f;

            float cx = _leftStageRect.X + _leftStageRect.Width * 0.5f;
            float cy = _leftStageRect.Y + _leftStageRect.Height * 0.58f;
            float u = _careTime / _careDuration;

            if (_activeCare == CareActionType.FeedFood && u > 0.15f && u < 0.78f)
            {
                // Flying crunchy golden kibble crumbs
                SpawnBurst(cx - S(42), cy + S(2), 2, 0, Color.FromArgb(196, 134, 52));
            }
            else if (_activeCare == CareActionType.FeedCan && u > 0.15f && u < 0.85f)
            {
                SpawnBurst(cx - S(38), cy - S(6), 2, 1, UiTheme.Amber);
                SpawnBurst(cx - S(42), cy, 1, 2, Color.FromArgb(255, 220, 110));
            }
            else if (_activeCare == CareActionType.ScoopLitter && u > 0.45f)
            {
                // Fresh clean mint/sky sparkles
                SpawnBurst(cx + S(62), cy - S(8), 2, 2, Color.FromArgb(64, 196, 160));
            }
            else if (_activeCare == CareActionType.GroomHaircut && u > 0.15f && u < 0.72f)
            {
                // Soft floating fur tufts matching active coat color!
                SpawnBurst(cx + ((float)_rng.NextDouble() - 0.5f) * S(40), cy - S(36), 2, 0, _coat.Fur);
            }
            else if (_activeCare == CareActionType.GroomHaircut && u >= 0.72f)
            {
                SpawnBurst(cx, cy - S(42), 2, 2, UiTheme.Amber);
            }
            else if (_activeCare == CareActionType.BeautySpa)
            {
                Color[] bubs = new Color[] { Color.FromArgb(170, 215, 255), Color.FromArgb(255, 198, 220), Color.FromArgb(255, 232, 165) };
                SpawnBurst(cx + ((float)_rng.NextDouble() - 0.5f) * S(60), cy - S(15), 2, 3, bubs[_rng.Next(bubs.Length)]);
            }
            else if (_activeCare == CareActionType.PetCat)
            {
                SpawnBurst(cx, cy - S(45), 2, 1, Color.FromArgb(240, 108, 120));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);
            ComputeLayout();

            // Seamless unified warm vertical gradient
            Form f = FindForm();
            int totalH = f != null ? f.ClientSize.Height : Height;
            Point locInForm = f != null ? f.PointToClient(PointToScreen(Point.Empty)) : Point.Empty;
            UiTheme.PaintUnifiedGradient(g, ClientRectangle, totalH, locInForm.Y);

            DrawStatusCard(g);
            DrawLivingRoomStage(g);
            DrawCareDock(g);
            DrawShopCard(g);
        }

        private void DrawCardSurface(Graphics g, RectangleF r, float radius)
        {
            for (int i = 2; i >= 1; i--)
            {
                RectangleF sh = new RectangleF(r.X, r.Y + i * S(2), r.Width, r.Height);
                using (GraphicsPath shp = CatRenderer.CreateRoundedRect(sh, radius))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(10, 0, 0, 0))) g.FillPath(sb, shp);
            }
            using (GraphicsPath cp = CatRenderer.CreateRoundedRect(r, radius))
            using (SolidBrush cb = new SolidBrush(UiTheme.CardBg))
            using (Pen bp = new Pen(UiTheme.CardBorder, Math.Max(1f, _dpi)))
            {
                g.FillPath(cb, cp);
                g.DrawPath(bp, cp);
            }
        }

        private void DrawStatusCard(Graphics g)
        {
            DrawCardSurface(g, _statusCardRect, S(18));

            float x = _statusCardRect.X + S(18);
            float y = _statusCardRect.Y + S(12);
            float innerW = _statusCardRect.Width - S(36);

            // Title + Bond Rank badge
            using (Font tf = UiTheme.MakeFont(14f, _dpi, FontStyle.Bold))
            using (SolidBrush ink = new SolidBrush(UiTheme.Ink))
            {
                string title = _companion.Owner + " 的专属小猫";
                g.DrawString(title, tf, ink, x, y);
                SizeF tsz = g.MeasureString(title, tf);

                string rank = "♥ " + _companion.GetBondRank();
                using (Font rf = UiTheme.MakeFont(11f, _dpi, FontStyle.Bold))
                {
                    SizeF rsz = g.MeasureString(rank, rf);
                    RectangleF rr = new RectangleF(x + tsz.Width + S(8), y + S(1), rsz.Width + S(16), S(21));
                    using (GraphicsPath rp = CatRenderer.CreateRoundedRect(rr, rr.Height * 0.5f))
                    using (SolidBrush rb = new SolidBrush(UiTheme.AmberTint))
                    using (SolidBrush rt = new SolidBrush(Color.FromArgb(156, 102, 10)))
                    using (StringFormat csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        g.FillPath(rb, rp);
                        g.DrawString(rank, rf, rt, rr, csf);
                    }
                }
            }

            // Right coin badge inside status bar (crisp vector gold coin + count, zero emoji tofu!)
            string coinTxt = _settings.Coins + " 喵币";
            using (Font cf = UiTheme.MakeFont(12.2f, _dpi, FontStyle.Bold))
            {
                SizeF csz = g.MeasureString(coinTxt, cf);
                float cw = csz.Width + S(36);
                RectangleF cr = new RectangleF(_statusCardRect.Right - S(18) - cw, y - S(1), cw, S(24));
                using (GraphicsPath cp = CatRenderer.CreateRoundedRect(cr, cr.Height * 0.5f))
                using (SolidBrush cb = new SolidBrush(UiTheme.Ink))
                using (SolidBrush ct = new SolidBrush(UiTheme.Amber))
                using (StringFormat lsf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
                {
                    g.FillPath(cb, cp);
                    DrawGoldCoinIcon(g, cr.X + S(14), cr.Y + cr.Height * 0.5f, S(6.5f));
                    g.DrawString(coinTxt, cf, ct, new RectangleF(cr.X + S(25), cr.Y, cr.Width - S(26), cr.Height), lsf);
                }
            }

            // 4 sleek meter bars across bottom half
            float barY = _statusCardRect.Y + S(46);
            float colGap = S(14);
            float colW = (innerW - colGap * 3f) / 4f;
            DrawStatMeter(g, x + colW * 0f + colGap * 0f, barY, colW, "亲密度", _settings.Intimacy, Color.FromArgb(236, 102, 114));
            DrawStatMeter(g, x + colW * 1f + colGap * 1f, barY, colW, "饱食度", _settings.Hunger, UiTheme.Amber);
            DrawStatMeter(g, x + colW * 2f + colGap * 2f, barY, colW, "整洁度", _settings.Cleanliness, Color.FromArgb(56, 178, 142));
            DrawStatMeter(g, x + colW * 3f + colGap * 3f, barY, colW, "毛发度", _settings.Grooming, Color.FromArgb(91, 155, 240));
        }

        private void DrawStatMeter(Graphics g, float x, float y, float w, string label, float val, Color fillCol)
        {
            using (Font lf = UiTheme.MakeFont(11f, _dpi, FontStyle.Bold))
            using (SolidBrush mb = new SolidBrush(UiTheme.Muted))
            using (SolidBrush ib = new SolidBrush(UiTheme.Ink))
            {
                g.DrawString(label, lf, mb, x, y);
                string vs = ((int)Math.Round(val)).ToString() + "%";
                SizeF vsz = g.MeasureString(vs, lf);
                g.DrawString(vs, lf, ib, x + w - vsz.Width, y);
            }

            float ty = y + S(20);
            float th = S(8);
            RectangleF tr = new RectangleF(x, ty, w, th);
            using (GraphicsPath tp = CatRenderer.CreateRoundedRect(tr, th * 0.5f))
            using (SolidBrush tb = new SolidBrush(UiTheme.TrackBg)) g.FillPath(tb, tp);

            float fw = Math.Max(th, w * MathUtil.Clamp01(val / 100f));
            RectangleF fr = new RectangleF(x, ty, fw, th);
            using (GraphicsPath fp = CatRenderer.CreateRoundedRect(fr, th * 0.5f))
            using (SolidBrush fb = new SolidBrush(fillCol)) g.FillPath(fb, fp);
        }

        private void DrawLivingRoomStage(Graphics g)
        {
            DrawCardSurface(g, _leftStageRect, S(20));

            GraphicsState clipState = g.Save();
            using (GraphicsPath stageClip = CatRenderer.CreateRoundedRect(_leftStageRect, S(20)))
            {
                g.SetClip(stageClip, CombineMode.Intersect);

                // Warm cozy indoor living room background (soft sunlit wall + warm oak floor)
                float floorY = _leftStageRect.Y + _leftStageRect.Height * 0.64f;
                using (LinearGradientBrush wallBr = new LinearGradientBrush(
                    new PointF(0, _leftStageRect.Y), new PointF(0, floorY),
                    Color.FromArgb(252, 250, 245), Color.FromArgb(244, 240, 232)))
                {
                    g.FillRectangle(wallBr, _leftStageRect.X, _leftStageRect.Y, _leftStageRect.Width, floorY - _leftStageRect.Y);
                }
                using (LinearGradientBrush floorBr = new LinearGradientBrush(
                    new PointF(0, floorY), new PointF(0, _leftStageRect.Bottom),
                    Color.FromArgb(236, 224, 206), Color.FromArgb(226, 212, 190)))
                {
                    g.FillRectangle(floorBr, _leftStageRect.X, floorY, _leftStageRect.Width, _leftStageRect.Bottom - floorY);
                }
                using (Pen baseLine = new Pen(Color.FromArgb(215, 204, 188), Math.Max(1f, _dpi)))
                {
                    g.DrawLine(baseLine, _leftStageRect.X, floorY, _leftStageRect.Right, floorY);
                }

                // Cozy golden circular rug
                float cx = _leftStageRect.X + _leftStageRect.Width * 0.5f;
                float cy = floorY + (_leftStageRect.Bottom - floorY) * 0.42f;
                float rugRx = Math.Min(_leftStageRect.Width * 0.36f, S(165));
                float rugRy = rugRx * 0.36f;
                using (SolidBrush rug = new SolidBrush(Color.FromArgb(245, 212, 120)))
                using (Pen rugRim = new Pen(Color.FromArgb(228, 182, 72), Math.Max(1.5f, S(2))))
                {
                    g.FillEllipse(rug, cx - rugRx, cy - rugRy, rugRx * 2f, rugRy * 2f);
                    g.DrawEllipse(rugRim, cx - rugRx + S(4), cy - rugRy + S(2), rugRx * 2f - S(8), rugRy * 2f - S(4));
                }

                // Evaluate Cat Pose for the active care animation!
                float wallT = (float)_clock.Elapsed.TotalSeconds;
                float u = (_activeCare != CareActionType.None) ? MathUtil.Clamp01(_careTime / _careDuration) : 0f;
                float catDrawX = cx;
                float catDrawY = cy;
                CatPose pose = BuildCareCatPose(wallT, u, ref catDrawX, ref catDrawY);

                // Props BEHIND cat (if any)
                if (_activeCare == CareActionType.ScoopLitter)
                {
                    DrawLitterBoxProp(g, cx + S(74), cy + S(4), u, false);
                }

                // Render the Cat!
                float catScale = 2.05f * _dpi;
                CatRenderer.Render(g, pose, _skel, _coat, catDrawX, catDrawY, catScale, _settings.ShowStickerOutline, _settings.ShowShadow, false);

                // Post-haircut adorable golden ribbon bow near cat's ear!
                if (_ribbonTimer > 0f)
                {
                    float hx, hy, hd;
                    MathUtil.Project(_skel.Head, catScale, catDrawX, catDrawY, out hx, out hy, out hd);
                    DrawCuteRibbonBow(g, hx + S(12), hy - S(28), _dpi);
                }

                // Props IN FRONT OF cat (interactive animated bowl, can, litter scoop, clipper, petting glow!)
                if (_activeCare == CareActionType.FeedFood)
                {
                    DrawFoodBowlProp(g, cx - S(58), cy + S(6), u);
                }
                else if (_activeCare == CareActionType.FeedCan)
                {
                    DrawGourmetCanProp(g, cx - S(56), cy + S(6), u);
                }
                else if (_activeCare == CareActionType.ScoopLitter)
                {
                    DrawLitterBoxProp(g, cx + S(74), cy + S(4), u, true);
                }
                else if (_activeCare == CareActionType.GroomHaircut)
                {
                    DrawClipperProp(g, catDrawX, catDrawY - S(46), u, wallT);
                }
                else if (_activeCare == CareActionType.PetCat)
                {
                    DrawPettingGlow(g, catDrawX, catDrawY - S(58), u);
                }

                // Render particles (kibble crumbs, fur tufts, hearts, clean sparkles, spa bubbles!)
                DrawParticles(g);

                // Room Speech Bubble above cat
                if (_roomSpeechTimer > 0.01f && !string.IsNullOrEmpty(_roomSpeech))
                {
                    CatRenderer.DrawGreetingBubble(g, catDrawX, catDrawY - S(82), _roomSpeech, _roomSpeechTimer, _roomSpeechMax, _dpi, _leftStageRect.Right - S(8));
                }
                else if (_activeCare == CareActionType.None)
                {
                    using (Font hf = UiTheme.MakeFont(11f, _dpi, FontStyle.Regular))
                    using (SolidBrush hb = new SolidBrush(UiTheme.Subtle))
                    using (StringFormat csf = new StringFormat { Alignment = StringAlignment.Center })
                    {
                        g.DrawString("点击猫咪摸摸头，或选择下方互动照顾它 · 亲密度会随时间缓慢下降哦", hf, hb,
                            new RectangleF(_leftStageRect.X + S(10), _leftStageRect.Y + S(10), _leftStageRect.Width - S(20), S(22)), csf);
                    }
                }
            }
            g.Restore(clipState);
        }

        private CatPose BuildCareCatPose(float wallT, float u, ref float catX, ref float catY)
        {
            if (_activeCare == CareActionType.None)
            {
                ClipId idleClip = (_settings.Hunger < 25f || _settings.Intimacy < 30f) ? ClipId.Sit : ClipId.Idle;
                CatPose p = CatAnimations.Evaluate(idleClip, (wallT * 0.25f) % 1f, 2.35f, wallT, false, 1f);
                return p;
            }

            if (_activeCare == CareActionType.FeedFood || _activeCare == CareActionType.FeedCan)
            {
                // Cat steps slightly left toward bowl, lowers head eagerly to munch rhythmically, then purrs!
                if (u < 0.78f)
                {
                    float eatU = u / 0.78f;
                    catX -= MathUtil.SmoothStep(0f, 0.16f, eatU) * S(18);
                    CatPose p = CatAnimations.Evaluate(ClipId.Idle, (wallT * 0.5f) % 1f, 3.05f, wallT, false, 1f);
                    float chew = (float)Math.Sin(wallT * 18.0f);
                    p.ChestY = 13.0f + chew * 0.6f;
                    p.HeadOffset = new Vec3(10.5f, 3.8f + chew * 1.1f, 0f);
                    p.HeadPitch = -0.45f + chew * 0.14f;
                    p.MouthOpen = Math.Max(0f, chew) * 0.75f;
                    p.EyeMode = EyeMode.Happy;
                    p.TailLift = 0.92f;
                    p.TailWag = (float)Math.Sin(wallT * 6.5f) * 0.35f;
                    return p;
                }
                else
                {
                    float happyU = (u - 0.78f) / 0.22f;
                    return CatAnimations.Evaluate(ClipId.PurrTurn, happyU * 0.55f, 2.35f, wallT, false, 1f);
                }
            }

            if (_activeCare == CareActionType.ScoopLitter)
            {
                // Watches gratefully then does a joyful PurrTurn!
                if (u < 0.55f)
                {
                    CatPose p = CatAnimations.Evaluate(ClipId.Sit, (wallT * 0.3f) % 1f, 0.45f, wallT, false, 1f);
                    p.LookX = 0.85f;
                    p.HeadYaw = 0.18f;
                    return p;
                }
                else
                {
                    return CatAnimations.Evaluate(ClipId.PurrTurn, (u - 0.55f) / 0.45f, 2.25f, wallT, false, 1f);
                }
            }

            if (_activeCare == CareActionType.GroomHaircut)
            {
                // Sits obediently during clippers with adorable shy blink, then strikes proud happy pose!
                CatPose p = CatAnimations.Evaluate(ClipId.Sit, (wallT * 0.35f) % 1f, 2.35f, wallT, false, 1f);
                if (u < 0.72f)
                {
                    p.HeadRoll = (float)Math.Sin(wallT * 5.0f) * 0.12f;
                    p.EarPitchL = 0.25f;
                    p.EarPitchR = 0.25f;
                    p.EyeMode = (Math.Sin(wallT * 4f) > 0.3) ? EyeMode.Happy : EyeMode.Normal;
                }
                else
                {
                    p.EyeMode = EyeMode.Happy;
                    p.PurrFx = 1.0f;
                    p.PurrPhase = u;
                }
                return p;
            }

            if (_activeCare == CareActionType.BeautySpa)
            {
                // Blissful purring spa pose surrounded by bubbles
                CatPose p = CatAnimations.Evaluate(ClipId.Sit, (wallT * 0.3f) % 1f, 2.15f, wallT, false, 1f);
                p.EyeMode = EyeMode.Happy;
                p.HeadRoll = (float)Math.Sin(wallT * 2.8f) * 0.15f;
                p.PurrFx = 1.0f;
                p.PurrPhase = u * 1.5f;
                return p;
            }

            // PetCat
            CatPose pet = CatAnimations.Evaluate(ClipId.PurrTurn, u, 2.35f, wallT, false, 1f);
            return pet;
        }

        // ---- Bespoke Animated Care Props ----

        private void DrawFoodBowlProp(Graphics g, float cx, float cy, float u)
        {
            float slide = (0.35f + 0.65f * MathUtil.EaseOutCubic(MathUtil.Clamp01(u / 0.12f))) * (1f - MathUtil.SmoothStep(0.88f, 1.0f, u));
            if (slide <= 0.02f) return;
            float s = _dpi * (0.65f + 0.35f * slide);

            // Ground shadow
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
                g.FillEllipse(sh, cx - 26f * s, cy + 5f * s, 52f * s, 14f * s);

            // Ceramic trapezoid bowl body
            PointF[] body = new PointF[]
            {
                new PointF(cx - 21f * s, cy - 2f * s),
                new PointF(cx + 21f * s, cy - 2f * s),
                new PointF(cx + 25f * s, cy + 12f * s),
                new PointF(cx - 25f * s, cy + 12f * s)
            };
            using (SolidBrush bb = new SolidBrush(Color.FromArgb(245, 243, 238)))
            using (Pen bp = new Pen(Color.FromArgb(196, 190, 178), 1.6f * s))
            {
                g.FillPolygon(bb, body);
                g.DrawPolygon(bp, body);
            }
            // Cute amber paw stripe on bowl
            using (SolidBrush sb = new SolidBrush(UiTheme.Amber))
                g.FillEllipse(sb, cx - 4f * s, cy + 2f * s, 8f * s, 6f * s);

            // Bowl rim interior
            using (SolidBrush rim = new SolidBrush(Color.FromArgb(220, 214, 202)))
                g.FillEllipse(rim, cx - 21f * s, cy - 8f * s, 42f * s, 12f * s);

            // Crunchy kibble mound shrinking steadily as cat eats!
            float foodLeft = 1.0f - MathUtil.Clamp01((u - 0.12f) / 0.65f);
            if (foodLeft > 0.04f)
            {
                int pellets = (int)Math.Ceiling(foodLeft * 11f);
                using (SolidBrush kb = new SolidBrush(Color.FromArgb(182, 114, 42)))
                using (SolidBrush kb2 = new SolidBrush(Color.FromArgb(150, 88, 28)))
                {
                    for (int i = 0; i < pellets; i++)
                    {
                        float px = cx + ((i * 19 % 28) - 14f) * s;
                        float py = cy - (2f + (i * 11 % 6) * foodLeft) * s;
                        g.FillEllipse((i % 2 == 0) ? kb : kb2, px - 3.6f * s, py - 2.6f * s, 7.2f * s, 5.2f * s);
                    }
                }
            }
        }

        private void DrawGourmetCanProp(Graphics g, float cx, float cy, float u)
        {
            float slide = (0.35f + 0.65f * MathUtil.EaseOutCubic(MathUtil.Clamp01(u / 0.12f))) * (1f - MathUtil.SmoothStep(0.88f, 1.0f, u));
            if (slide <= 0.02f) return;
            float s = _dpi * (0.65f + 0.35f * slide);

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
                g.FillEllipse(sh, cx - 24f * s, cy + 5f * s, 48f * s, 13f * s);

            // Luxury gold/coral tin can cylinder
            RectangleF tin = new RectangleF(cx - 20f * s, cy - 5f * s, 40f * s, 18f * s);
            using (GraphicsPath tp = CatRenderer.CreateRoundedRect(tin, 4f * s))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(242, 186, 62)))
            using (Pen pen = new Pen(Color.FromArgb(176, 126, 28), 1.5f * s))
            {
                g.FillPath(tb, tp);
                g.DrawPath(pen, tp);
            }
            // Rolled open silver lid at back
            using (SolidBrush lid = new SolidBrush(Color.FromArgb(226, 228, 232)))
            using (Pen lp = new Pen(Color.FromArgb(155, 160, 166), 1.3f * s))
            {
                g.FillEllipse(lid, cx - 18f * s, cy - 22f * s, 32f * s, 12f * s);
                g.DrawEllipse(lp, cx - 18f * s, cy - 22f * s, 32f * s, 12f * s);
            }
            // Gourmet pink salmon chunks inside shrinking as eaten
            float left = 1.0f - MathUtil.Clamp01((u - 0.14f) / 0.65f);
            using (SolidBrush inner = new SolidBrush(Color.FromArgb(204, 206, 210)))
                g.FillEllipse(inner, cx - 19f * s, cy - 10f * s, 38f * s, 10f * s);
            if (left > 0.05f)
            {
                using (SolidBrush salmon = new SolidBrush(Color.FromArgb(246, 134, 114)))
                    g.FillEllipse(salmon, cx - 16f * s * left, cy - 9f * s, 32f * s * left, 8f * s * left);
            }
        }

        private void DrawLitterBoxProp(Graphics g, float cx, float cy, float u, bool foregroundScoop)
        {
            float slide = (0.35f + 0.65f * MathUtil.EaseOutCubic(MathUtil.Clamp01(u / 0.12f))) * (1f - MathUtil.SmoothStep(0.88f, 1.0f, u));
            if (slide <= 0.02f) return;
            float s = _dpi * (0.68f + 0.32f * slide);

            if (!foregroundScoop)
            {
                using (SolidBrush sh = new SolidBrush(Color.FromArgb(38, 0, 0, 0)))
                    g.FillEllipse(sh, cx - 38f * s, cy + 8f * s, 76f * s, 16f * s);

                // Pastel sky litter box tray
                RectangleF box = new RectangleF(cx - 34f * s, cy - 8f * s, 68f * s, 24f * s);
                using (GraphicsPath bp = CatRenderer.CreateRoundedRect(box, 7f * s))
                using (SolidBrush bb = new SolidBrush(Color.FromArgb(148, 204, 216)))
                using (Pen pen = new Pen(Color.FromArgb(98, 158, 172), 1.6f * s))
                {
                    g.FillPath(bb, bp);
                    g.DrawPath(pen, bp);
                }
                // Warm sand bed inside
                using (SolidBrush sand = new SolidBrush(Color.FromArgb(236, 224, 198)))
                    g.FillEllipse(sand, cx - 29f * s, cy - 12f * s, 58f * s, 15f * s);

                // 3 clumps that vanish one-by-one as the scoop cleans!
                int clumpsLeft = (u < 0.28f) ? 3 : ((u < 0.48f) ? 2 : ((u < 0.65f) ? 1 : 0));
                using (SolidBrush cb = new SolidBrush(Color.FromArgb(148, 114, 78)))
                {
                    if (clumpsLeft >= 1) g.FillEllipse(cb, cx - 14f * s, cy - 7f * s, 9f * s, 6f * s);
                    if (clumpsLeft >= 2) g.FillEllipse(cb, cx + 2f * s, cy - 9f * s, 8f * s, 6f * s);
                    if (clumpsLeft >= 3) g.FillEllipse(cb, cx + 13f * s, cy - 6f * s, 9f * s, 5.5f * s);
                }
            }
            else if (u < 0.78f)
            {
                // Animated litter scoop sifting cleanly across the box!
                float sift = (float)Math.Sin(u * MathUtil.TWO_PI * 3.5f);
                float sx = cx + sift * 18f * s;
                float sy = cy - 18f * s - Math.Abs(sift) * 8f * s;

                using (Pen handle = new Pen(Color.FromArgb(245, 165, 62), 4.5f * s))
                {
                    handle.StartCap = LineCap.Round; handle.EndCap = LineCap.Round;
                    g.DrawLine(handle, sx + 12f * s, sy - 16f * s, sx - 2f * s, sy + 2f * s);
                }
                RectangleF head = new RectangleF(sx - 14f * s, sy - 2f * s, 18f * s, 13f * s);
                using (GraphicsPath hp = CatRenderer.CreateRoundedRect(head, 3f * s))
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(248, 246, 240)))
                using (Pen pen = new Pen(Color.FromArgb(190, 145, 60), 1.5f * s))
                {
                    g.FillPath(hb, hp);
                    g.DrawPath(pen, hp);
                    // Scoop slots
                    for (int k = 0; k < 3; k++)
                        g.DrawLine(pen, head.X + (4.5f + k * 4.5f) * s, head.Y + 2f * s, head.X + (4.5f + k * 4.5f) * s, head.Bottom - 2f * s);
                }
            }
        }

        private void DrawClipperProp(Graphics g, float catCx, float catTopY, float u, float wallT)
        {
            if (u > 0.76f) return;
            float s = _dpi;
            // Smooth grooming sweep orbiting gently around head & back
            float sweep = (float)Math.Sin(u * MathUtil.TWO_PI * 2.2f);
            float buzz = (float)Math.Sin(wallT * 60f) * 1.4f * s;
            float cx = catCx + sweep * 34f * s + buzz;
            float cy = catTopY - 8f * s + (float)Math.Cos(u * MathUtil.TWO_PI * 2.2f) * 14f * s;

            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(-28f + sweep * 22f);

            // Sleek cordless pet clipper body (white + warm amber grip + metallic comb blade)
            RectangleF body = new RectangleF(-8f * s, -22f * s, 16f * s, 32f * s);
            using (GraphicsPath bp = CatRenderer.CreateRoundedRect(body, 6f * s))
            using (SolidBrush wb = new SolidBrush(Color.FromArgb(250, 250, 248)))
            using (Pen bd = new Pen(UiTheme.Ink, 1.5f * s))
            {
                g.FillPath(wb, bp);
                g.DrawPath(bd, bp);
            }
            using (SolidBrush amb = new SolidBrush(UiTheme.Amber))
                g.FillRectangle(amb, -6f * s, -6f * s, 12f * s, 11f * s);
            // Silver trimmer comb teeth at bottom
            using (SolidBrush blade = new SolidBrush(Color.FromArgb(186, 190, 196)))
                g.FillRectangle(blade, -9f * s, 9f * s, 18f * s, 6f * s);
            // Tiny buzz vibration lines
            using (Pen vp = new Pen(Color.FromArgb(160, 233, 181, 58), 1.4f * s))
            {
                g.DrawArc(vp, -15f * s, 4f * s, 8f * s, 12f * s, 130f, 100f);
                g.DrawArc(vp, 7f * s, 4f * s, 8f * s, 12f * s, -50f, 100f);
            }
            g.Restore(st);
        }

        private void DrawCuteRibbonBow(Graphics g, float cx, float cy, float s)
        {
            PointF[] leftWing = new PointF[] { new PointF(cx, cy), new PointF(cx - 9f * s, cy - 5f * s), new PointF(cx - 8f * s, cy + 5f * s) };
            PointF[] rightWing = new PointF[] { new PointF(cx, cy), new PointF(cx + 9f * s, cy - 5f * s), new PointF(cx + 8f * s, cy + 5f * s) };
            using (Pen wp = new Pen(Color.FromArgb(246, 246, 243), 2.5f * s))
            using (SolidBrush rb = new SolidBrush(Color.FromArgb(240, 102, 118)))
            using (SolidBrush knot = new SolidBrush(UiTheme.Amber))
            {
                wp.LineJoin = LineJoin.Round;
                g.DrawPolygon(wp, leftWing);
                g.DrawPolygon(wp, rightWing);
                g.FillPolygon(rb, leftWing);
                g.FillPolygon(rb, rightWing);
                g.FillEllipse(knot, cx - 2.8f * s, cy - 2.8f * s, 5.6f * s, 5.6f * s);
            }
        }

        private void DrawPettingGlow(Graphics g, float cx, float cy, float u)
        {
            float sway = (float)Math.Sin(u * MathUtil.TWO_PI * 3f) * S(18);
            float r = S(26);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(cx + sway - r, cy - r * 0.6f, r * 2f, r * 1.2f);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = Color.FromArgb(90, 233, 181, 58);
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, 233, 181, 58) };
                    g.FillPath(pgb, gp);
                }
            }
        }

        private void DrawParticles(Graphics g)
        {
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                float fade = 1f - MathUtil.Clamp01(p.Life / p.MaxLife);
                int a = (int)(235 * fade);
                if (a < 6) continue;

                if (p.Kind == 0)
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(a, p.Col)))
                        g.FillEllipse(b, p.X - p.Size * 0.5f, p.Y - p.Size * 0.5f, p.Size, p.Size * 0.8f);
                }
                else if (p.Kind == 1)
                {
                    float r = p.Size * 0.65f;
                    using (GraphicsPath hp = new GraphicsPath())
                    {
                        hp.AddBezier(p.X, p.Y + r, p.X - r * 1.4f, p.Y, p.X - r * 1.2f, p.Y - r, p.X, p.Y - r * 0.3f);
                        hp.AddBezier(p.X, p.Y - r * 0.3f, p.X + r * 1.2f, p.Y - r, p.X + r * 1.4f, p.Y, p.X, p.Y + r);
                        hp.CloseFigure();
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(a, p.Col))) g.FillPath(b, hp);
                    }
                }
                else if (p.Kind == 2)
                {
                    // 4-point sparkle star
                    float r = p.Size * 0.9f;
                    PointF[] pts = new PointF[]
                    {
                        new PointF(p.X, p.Y - r), new PointF(p.X + r * 0.3f, p.Y - r * 0.3f),
                        new PointF(p.X + r, p.Y), new PointF(p.X + r * 0.3f, p.Y + r * 0.3f),
                        new PointF(p.X, p.Y + r), new PointF(p.X - r * 0.3f, p.Y + r * 0.3f),
                        new PointF(p.X - r, p.Y), new PointF(p.X - r * 0.3f, p.Y - r * 0.3f)
                    };
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(a, p.Col))) g.FillPolygon(b, pts);
                }
                else
                {
                    // Glossy translucent soap bubble
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb((int)(a * 0.38f), p.Col)))
                    using (Pen rim = new Pen(Color.FromArgb(a, p.Col), Math.Max(1.1f, _dpi * 1.2f)))
                    {
                        g.FillEllipse(fill, p.X - p.Size, p.Y - p.Size, p.Size * 2f, p.Size * 2f);
                        g.DrawEllipse(rim, p.X - p.Size, p.Y - p.Size, p.Size * 2f, p.Size * 2f);
                    }
                    using (SolidBrush glint = new SolidBrush(Color.FromArgb(a, Color.White)))
                        g.FillEllipse(glint, p.X - p.Size * 0.55f, p.Y - p.Size * 0.55f, p.Size * 0.45f, p.Size * 0.45f);
                }
            }
        }

        private void DrawCareDock(Graphics g)
        {
            using (Font tf = UiTheme.MakeFont(12f, _dpi, FontStyle.Bold))
            using (Font subf = UiTheme.MakeFont(10.5f, _dpi, FontStyle.Regular))
            using (StringFormat csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i < _careButtons.Length; i++)
                {
                    CareBtn b = _careButtons[i];
                    bool active = (_activeCare == b.Action);
                    bool hover = (i == _hoverCareIdx);

                    Color bg = active ? UiTheme.Amber : (hover ? Color.White : UiTheme.CardBg);
                    Color bd = active ? UiTheme.Amber : (hover ? UiTheme.Ink : UiTheme.CardBorder);

                    using (GraphicsPath gp = CatRenderer.CreateRoundedRect(b.Rect, S(14)))
                    using (SolidBrush sb = new SolidBrush(bg))
                    using (Pen pen = new Pen(bd, Math.Max(1f, _dpi)))
                    {
                        g.FillPath(sb, gp);
                        g.DrawPath(pen, gp);
                    }

                    // Mini crisp vector icon at top of care button
                    DrawCareIcon(g, b.Action, b.Rect.X + b.Rect.Width * 0.5f, b.Rect.Y + S(19), _dpi);

                    using (SolidBrush tb = new SolidBrush(UiTheme.Ink))
                        g.DrawString(b.Title, tf, tb, new RectangleF(b.Rect.X, b.Rect.Y + S(33), b.Rect.Width, S(19)), csf);

                    string stockStr;
                    Color stockCol = UiTheme.Muted;
                    if (!b.ItemId.HasValue)
                    {
                        stockStr = "免费互动";
                        stockCol = Color.FromArgb(46, 134, 72);
                    }
                    else
                    {
                        int cnt = _companion.GetItemCount(b.ItemId.Value);
                        stockStr = (b.Action == CareActionType.ScoopLitter && cnt == 0) ? "可免费铲" : ("库存 " + cnt);
                        if (cnt == 0 && b.Action != CareActionType.ScoopLitter) stockCol = UiTheme.Danger;
                    }
                    using (SolidBrush sb2 = new SolidBrush(active ? UiTheme.Ink : stockCol))
                        g.DrawString(stockStr, subf, sb2, new RectangleF(b.Rect.X, b.Rect.Y + S(51), b.Rect.Width, S(16)), csf);
                }
            }
        }

        private static void DrawCareIcon(Graphics g, CareActionType action, float cx, float cy, float d)
        {
            switch (action)
            {
                case CareActionType.FeedFood:
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(196, 126, 46)))
                    {
                        g.FillEllipse(b, cx - 8f * d, cy - 2f * d, 16f * d, 9f * d);
                        g.FillEllipse(b, cx - 5f * d, cy - 6f * d, 5f * d, 5f * d);
                        g.FillEllipse(b, cx + 1f * d, cy - 6f * d, 5f * d, 5f * d);
                    }
                    break;
                case CareActionType.FeedCan:
                    using (SolidBrush b = new SolidBrush(UiTheme.Amber))
                    using (SolidBrush f = new SolidBrush(Color.FromArgb(242, 118, 102)))
                    {
                        g.FillRectangle(b, cx - 8f * d, cy - 4f * d, 16f * d, 10f * d);
                        g.FillEllipse(f, cx - 7f * d, cy - 7f * d, 14f * d, 6f * d);
                    }
                    break;
                case CareActionType.ScoopLitter:
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(92, 178, 198)))
                    using (Pen p = new Pen(Color.FromArgb(60, 128, 148), 2.2f * d))
                    {
                        p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                        g.FillRectangle(b, cx - 8f * d, cy - 1f * d, 10f * d, 8f * d);
                        g.DrawLine(p, cx + 1f * d, cy + 1f * d, cx + 9f * d, cy - 7f * d);
                    }
                    break;
                case CareActionType.GroomHaircut:
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(88, 148, 232)))
                    using (SolidBrush t = new SolidBrush(Color.FromArgb(175, 180, 188)))
                    {
                        g.FillRectangle(b, cx - 5f * d, cy - 7f * d, 10f * d, 12f * d);
                        g.FillRectangle(t, cx - 6f * d, cy + 4f * d, 12f * d, 4f * d);
                    }
                    break;
                case CareActionType.BeautySpa:
                    using (SolidBrush b1 = new SolidBrush(Color.FromArgb(156, 206, 250)))
                    using (SolidBrush b2 = new SolidBrush(Color.FromArgb(246, 178, 204)))
                    {
                        g.FillEllipse(b1, cx - 8f * d, cy - 5f * d, 10f * d, 10f * d);
                        g.FillEllipse(b2, cx, cy - 7f * d, 8f * d, 8f * d);
                    }
                    break;
                case CareActionType.PetCat:
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(236, 102, 114)))
                    {
                        g.FillEllipse(b, cx - 7f * d, cy - 5f * d, 8f * d, 8f * d);
                        g.FillEllipse(b, cx - 1f * d, cy - 5f * d, 8f * d, 8f * d);
                        g.FillPolygon(b, new PointF[] { new PointF(cx - 7f * d, cy), new PointF(cx + 7f * d, cy), new PointF(cx, cy + 8f * d) });
                    }
                    break;
            }
        }

        private void DrawShopCard(Graphics g)
        {
            DrawCardSurface(g, _shopCardRect, S(20));

            float x = _shopCardRect.X + S(20);
            float y = _shopCardRect.Y + S(16);
            float innerW = _shopCardRect.Width - S(40);

            using (Font hf = UiTheme.MakeFont(15.5f, _dpi, FontStyle.Bold))
            using (Font subf = UiTheme.MakeFont(11.2f, _dpi, FontStyle.Regular))
            using (SolidBrush ink = new SolidBrush(UiTheme.Ink))
            using (SolidBrush muted = new SolidBrush(UiTheme.Muted))
            {
                g.DrawString("猫咪商城 · Cat Shop", hf, ink, x, y);
                g.DrawString("用亲密度兑换喵币，给主子囤猫粮、罐头与美容工具！", subf, muted, x, y + S(24));
            }

            // Exchange Banner Box (#FDF4DC)
            RectangleF exBox = new RectangleF(x - S(4), _shopCardRect.Y + S(64), innerW + S(8), S(76));
            using (GraphicsPath ep = CatRenderer.CreateRoundedRect(exBox, S(14)))
            using (SolidBrush eb = new SolidBrush(UiTheme.AmberTint))
            using (Pen epen = new Pen(Color.FromArgb(240, 212, 140), Math.Max(1f, _dpi)))
            {
                g.FillPath(eb, ep);
                g.DrawPath(epen, ep);
            }
            using (Font ef = UiTheme.MakeFont(11.5f, _dpi, FontStyle.Bold))
            using (SolidBrush et = new SolidBrush(Color.FromArgb(136, 88, 12)))
            {
                g.DrawString("亲密度兑换比例：10 点亲密度  ⇄  30 喵币", ef, et, x + S(6), _shopCardRect.Y + S(72));
            }

            // Exchange Pill Button + Daily Check-in Button
            DrawActionPill(g, _exchangeBtnRect, "兑换 +30 喵币", UiTheme.Amber, UiTheme.AmberHover, UiTheme.Ink, _hoverExchange);
            bool canCheck = _companion.CanDailyCheckIn();
            DrawActionPill(g, _checkInBtnRect, canCheck ? "每日签到 +25 币" : "今日已签到 ✓",
                canCheck ? UiTheme.Ink : UiTheme.TrackBg, Color.FromArgb(42, 42, 40),
                canCheck ? Color.White : UiTheme.Muted, _hoverCheckIn && canCheck);

            // 5 Shop Item Rows
            using (Font nf = UiTheme.MakeFont(12.5f, _dpi, FontStyle.Bold))
            using (Font df = UiTheme.MakeFont(10.8f, _dpi, FontStyle.Regular))
            using (Font bf = UiTheme.MakeFont(11.2f, _dpi, FontStyle.Bold))
            using (StringFormat csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i < _shopRows.Length; i++)
                {
                    ShopRow row = _shopRows[i];
                    RectangleF rr = row.RowRect;

                    using (GraphicsPath rp = CatRenderer.CreateRoundedRect(rr, S(12)))
                    using (SolidBrush rb = new SolidBrush(Color.FromArgb(244, 243, 239)))
                    using (Pen rpen = new Pen(UiTheme.CardBorder, Math.Max(1f, _dpi)))
                    {
                        g.FillPath(rb, rp);
                        g.DrawPath(rpen, rp);
                    }

                    // Mini item icon circle
                    float icx = rr.X + S(24);
                    float icy = rr.Y + rr.Height * 0.5f;
                    using (SolidBrush icbg = new SolidBrush(Color.White))
                        g.FillEllipse(icbg, icx - S(16), icy - S(16), S(32), S(32));
                    CareActionType iconKind = (CareActionType)(i + 1);
                    DrawCareIcon(g, iconKind, icx, icy, _dpi * 0.95f);

                    // Item name + owned stock + effect description
                    float tx = rr.X + S(48);
                    int stock = _companion.GetItemCount(row.Def.Id);
                    using (SolidBrush ink = new SolidBrush(UiTheme.Ink))
                    using (SolidBrush mut = new SolidBrush(UiTheme.Muted))
                    {
                        g.DrawString(row.Def.Name + "  (库存 " + stock + ")", nf, ink, tx, rr.Y + rr.Height * 0.16f);
                        g.DrawString(row.Def.Desc, df, mut, tx, rr.Y + rr.Height * 0.54f);
                    }

                    // Buy Pill Button with crisp vector gold coin icon
                    bool afford = _settings.Coins >= row.Def.PriceCoins;
                    bool hov = (i == _hoverShopIdx);
                    Color bBg = afford ? (hov ? UiTheme.AmberHover : UiTheme.Amber) : UiTheme.TrackBg;
                    Color bFg = afford ? UiTheme.Ink : UiTheme.Muted;
                    using (GraphicsPath bp = CatRenderer.CreateRoundedRect(row.BuyBtnRect, row.BuyBtnRect.Height * 0.5f))
                    using (SolidBrush bb = new SolidBrush(bBg))
                    using (SolidBrush tb = new SolidBrush(bFg))
                    {
                        g.FillPath(bb, bp);
                        DrawGoldCoinIcon(g, row.BuyBtnRect.X + S(16), row.BuyBtnRect.Y + row.BuyBtnRect.Height * 0.5f, S(6f));
                        g.DrawString(row.Def.PriceCoins + " 币", bf, tb, new RectangleF(row.BuyBtnRect.X + S(22), row.BuyBtnRect.Y, row.BuyBtnRect.Width - S(24), row.BuyBtnRect.Height), csf);
                    }
                }
            }

            // Bottom Shop Feedback Toast
            if (_toastTimer > 0.01f && !string.IsNullOrEmpty(_toastText))
            {
                RectangleF tr = new RectangleF(x, _shopCardRect.Bottom - S(34), innerW, S(24));
                Color tc = _toastError ? UiTheme.Danger : Color.FromArgb(40, 134, 72);
                using (Font tf = UiTheme.MakeFont(11.5f, _dpi, FontStyle.Bold))
                using (SolidBrush tb = new SolidBrush(tc))
                using (StringFormat csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(_toastText, tf, tb, tr, csf);
                }
            }
        }

        private static void DrawGoldCoinIcon(Graphics g, float cx, float cy, float r)
        {
            using (SolidBrush outer = new SolidBrush(Color.FromArgb(248, 196, 48)))
            using (Pen rim = new Pen(Color.FromArgb(172, 118, 16), Math.Max(1.0f, r * 0.22f)))
            using (SolidBrush shine = new SolidBrush(Color.FromArgb(255, 240, 175)))
            {
                g.FillEllipse(outer, cx - r, cy - r, r * 2f, r * 2f);
                g.DrawEllipse(rim, cx - r, cy - r, r * 2f, r * 2f);
                g.FillEllipse(shine, cx - r * 0.45f, cy - r * 0.45f, r * 0.45f, r * 0.45f);
            }
        }

        private void DrawActionPill(Graphics g, RectangleF r, string text, Color bg, Color hoverBg, Color fg, bool hover)
        {
            using (GraphicsPath gp = CatRenderer.CreateRoundedRect(r, r.Height * 0.5f))
            using (SolidBrush b = new SolidBrush(hover ? hoverBg : bg))
            using (Font f = UiTheme.MakeFont(11.8f, _dpi, FontStyle.Bold))
            using (SolidBrush tb = new SolidBrush(fg))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.FillPath(b, gp);
                g.DrawString(text, f, tb, r, sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
