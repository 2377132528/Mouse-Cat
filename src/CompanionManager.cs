using System;
using System.Collections.Generic;

namespace CatCursor
{
    public enum ShopItemId
    {
        CatFood,
        CatCan,
        LitterKit,
        Clipper,
        SpaKit
    }

    public class ShopItemDef
    {
        public ShopItemId Id;
        public string Name;
        public string Desc;
        public int PriceCoins;
        public float IntimacyGain;
        public float HungerGain;
        public float CleanGain;
        public float GroomGain;

        public ShopItemDef(ShopItemId id, string name, string desc, int price, float intimacy, float hunger, float clean, float groom)
        {
            Id = id;
            Name = name;
            Desc = desc;
            PriceCoins = price;
            IntimacyGain = intimacy;
            HungerGain = hunger;
            CleanGain = clean;
            GroomGain = groom;
        }
    }

    public enum CareActionType
    {
        None,
        FeedFood,
        FeedCan,
        ScoopLitter,
        GroomHaircut,
        BeautySpa,
        PetCat
    }

    // Manages time-of-day greetings, idle companion chatter, intimacy decay, and cat shop economy!
    public class CompanionManager
    {
        // Exchange rate: 10 Intimacy -> 30 Coins (keeps minimum 10 Intimacy so bond stays warm)
        public const float EXCHANGE_INTIMACY_COST = 10f;
        public const int EXCHANGE_COINS_GAIN = 30;
        public const int DAILY_CHECKIN_COINS = 25;

        public static readonly List<ShopItemDef> ShopItems = new List<ShopItemDef>
        {
            new ShopItemDef(ShopItemId.CatFood,   "香脆猫粮",     "亲密度 +12 · 饱食度 +28", 20, 12f, 28f,  0f,  0f),
            new ShopItemDef(ShopItemId.CatCan,    "豪华猫罐头",   "亲密度 +24 · 饱食度 +50", 45, 24f, 50f,  0f,  0f),
            new ShopItemDef(ShopItemId.LitterKit, "清香铲屎套装", "亲密度 +16 · 整洁度 +45", 25, 16f,  0f, 45f,  0f),
            new ShopItemDef(ShopItemId.Clipper,   "静音理发器",   "亲密度 +18 · 毛发度 +45", 35, 18f,  0f,  0f, 45f),
            new ShopItemDef(ShopItemId.SpaKit,    "精油保养 SPA", "亲密度 +22 · 整洁/毛发+35", 50, 22f,  0f, 35f, 35f)
        };

        private readonly AppSettings _settings;
        private readonly Random _rng = new Random();

        // Active desktop speech bubble text + remaining duration
        public string ActiveBubbleText = "";
        public float BubbleTimer = 0f;
        public float BubbleMaxDuration = 6.0f;

        private float _idleSeconds = 0f;
        private float _nextIdleChatThreshold = 52f;
        private float _lowIntimacyRemindCooldown = 0f;
        private float _petRewardCooldown = 0f;
        private float _autoSaveTimer = 0f;
        private bool _hadActivityThisTick = false;

        public event Action StateChanged;
        public event Action<string, bool> SpeechTriggered; // text, playMeow

        public CompanionManager(AppSettings settings)
        {
            _settings = settings;
            _nextIdleChatThreshold = 42f + (float)_rng.NextDouble() * 36f;
        }

        public string Owner
        {
            get
            {
                string n = (_settings.OwnerName ?? "").Trim();
                return n.Length > 0 ? n : "铲屎官";
            }
        }

        public string GetBondRank()
        {
            float v = _settings.Intimacy;
            if (v >= 90f) return "灵魂契合的挚爱";
            if (v >= 75f) return "超黏人的心肝宝贝";
            if (v >= 55f) return "亲密贴贴小伙伴";
            if (v >= 35f) return "有点想你的小猫";
            return "委屈求抱抱中";
        }

        // Called whenever real user activity happens (mouse movement, click, wheel, or typing)
        public void NotifyUserActivity(bool isDirectInteraction)
        {
            _idleSeconds = 0f;
            _hadActivityThisTick = true;

            if (isDirectInteraction && _petRewardCooldown <= 0f)
            {
                _petRewardCooldown = 25f;
                AddIntimacy(1.2f);
            }

            if (_settings.EnableCompanionGreetings)
            {
                TryTriggerTimeOfDayGreeting();
            }
        }

        public void Update(float dt)
        {
            dt = MathUtil.Clamp(dt, 0.001f, 0.1f);

            if (BubbleTimer > 0f)
            {
                BubbleTimer = Math.Max(0f, BubbleTimer - dt);
                if (BubbleTimer <= 0f) ActiveBubbleText = "";
            }
            if (_lowIntimacyRemindCooldown > 0f) _lowIntimacyRemindCooldown -= dt;
            if (_petRewardCooldown > 0f) _petRewardCooldown -= dt;

            // Intimacy & care metrics gently decay over real time so raising the cat feels alive!
            // ~0.75 Intimacy per 10 min, slightly faster if hungry/messy
            float decayMult = (_settings.Hunger < 30f || _settings.Cleanliness < 30f) ? 1.55f : 1.0f;
            float prevInt = _settings.Intimacy;
            _settings.Intimacy = MathUtil.Clamp(_settings.Intimacy - (0.00125f * decayMult) * dt, 0f, 100f);
            _settings.Hunger = MathUtil.Clamp(_settings.Hunger - 0.0022f * dt, 0f, 100f);
            _settings.Cleanliness = MathUtil.Clamp(_settings.Cleanliness - 0.0017f * dt, 0f, 100f);
            _settings.Grooming = MathUtil.Clamp(_settings.Grooming - 0.0013f * dt, 0f, 100f);

            _autoSaveTimer += dt;
            if (_autoSaveTimer >= 45f)
            {
                _autoSaveTimer = 0f;
                _settings.Save();
            }
            if ((int)prevInt != (int)_settings.Intimacy && StateChanged != null)
            {
                StateChanged();
            }

            // Track silent idle duration
            if (_hadActivityThisTick)
            {
                _hadActivityThisTick = false;
                _idleSeconds = 0f;
            }
            else
            {
                _idleSeconds += dt;
            }

            if (!_settings.EnableCompanionGreetings || BubbleTimer > 0.1f) return;

            // Low intimacy / care need reminder!
            if ((_settings.Intimacy < 42f || _settings.Hunger < 28f || _settings.Cleanliness < 28f) &&
                _lowIntimacyRemindCooldown <= 0f && _idleSeconds > 18f)
            {
                _lowIntimacyRemindCooldown = 160f;
                ShowSpeech(PickNeedReminder(), true, 7.2f);
                return;
            }

            // Periodic friendly idle companion chatter when user is quiet
            if (_idleSeconds >= _nextIdleChatThreshold)
            {
                _idleSeconds = 0f;
                _nextIdleChatThreshold = 75f + (float)_rng.NextDouble() * 65f;
                ShowSpeech(PickIdleChat(), false, 6.4f);
            }
        }

        // Time-of-day greetings:
        // Morning (work at 9:00, can trigger later: 06:00 ~ 11:19)
        // Noon (rest at 12:00, can trigger earlier: 11:20 ~ 13:45)
        // Afternoon (13:46 ~ 17:24)
        // Off-Work (6:00 PM off-work, can trigger earlier: 17:25 ~ 21:00)
        public bool TryTriggerTimeOfDayGreeting()
        {
            if (BubbleTimer > 0.5f) return false;

            DateTime now = DateTime.Now;
            string today = now.ToString("yyyy-MM-dd");
            int mins = now.Hour * 60 + now.Minute;

            // 早上好: 06:00 (360) ~ 11:19 (679)
            if (mins >= 360 && mins <= 679 && _settings.LastMorningDate != today)
            {
                _settings.LastMorningDate = today;
                _settings.Coins += 10; // Morning greeting bonus!
                AddIntimacy(3f);
                _settings.Save();
                ShowSpeech(PickMorningGreeting(), true, 7.8f);
                return true;
            }

            // 中午好: 11:20 (680) ~ 13:45 (825) — 12点午休可提前触发
            if (mins >= 680 && mins <= 825 && _settings.LastNoonDate != today)
            {
                _settings.LastNoonDate = today;
                AddIntimacy(2f);
                _settings.Save();
                ShowSpeech(PickNoonGreeting(), true, 7.8f);
                return true;
            }

            // 下午好: 13:46 (826) ~ 17:24 (1044)
            if (mins >= 826 && mins <= 1044 && _settings.LastAfternoonDate != today)
            {
                _settings.LastAfternoonDate = today;
                AddIntimacy(2f);
                _settings.Save();
                ShowSpeech(PickAfternoonGreeting(), true, 7.5f);
                return true;
            }

            // 快到6点下班啦: 17:25 (1045) ~ 21:30 (1290) — 6点下班可提前触发
            if (mins >= 1045 && mins <= 1290 && _settings.LastOffWorkDate != today)
            {
                _settings.LastOffWorkDate = today;
                _settings.Coins += 10;
                AddIntimacy(3f);
                _settings.Save();
                ShowSpeech(PickOffWorkGreeting(), true, 8.2f);
                return true;
            }

            return false;
        }

        // Manual preview button in Settings so user can immediately see current time-slot greeting!
        public string PreviewCurrentTimeGreeting()
        {
            int mins = DateTime.Now.Hour * 60 + DateTime.Now.Minute;
            string msg;
            if (mins >= 360 && mins <= 679) msg = PickMorningGreeting();
            else if (mins >= 680 && mins <= 825) msg = PickNoonGreeting();
            else if (mins >= 826 && mins <= 1044) msg = PickAfternoonGreeting();
            else if (mins >= 1045 && mins <= 1290) msg = PickOffWorkGreeting();
            else msg = Owner + "，夜深了辛苦啦！早点休息，明天本喵继续陪你喵~";

            ShowSpeech(msg, true, 7.5f);
            return msg;
        }

        public void ShowSpeech(string text, bool playMeow, float durationSec)
        {
            ActiveBubbleText = text;
            BubbleTimer = durationSec;
            BubbleMaxDuration = durationSec;
            if (SpeechTriggered != null) SpeechTriggered(text, playMeow);
        }

        private string PickMorningGreeting()
        {
            string o = Owner;
            string[] pool = new string[]
            {
                "早上好，" + o + "！新的一天开始啦，今天也要元气满满喵~",
                "早安 " + o + "！喝口热水唤醒活力，今天一定顺顺利利的！",
                "早上好呀 " + o + "！本喵已经就位啦，陪你一起元气开工喵~",
                "早安 " + o + "！今天也是闪闪发光的一天，加油冲鸭！"
            };
            return pool[_rng.Next(pool.Length)];
        }

        private string PickNoonGreeting()
        {
            string o = Owner;
            string[] pool = new string[]
            {
                "中午好，" + o + "！快到12点午休啦，记得好好吃顿午饭哦~",
                "午安 " + o + "！一上午辛苦啦，干饭休息一下充充电喵~",
                "中午好呀 " + o + "！马上到休息时间了，吃饱喝足下午更有劲！",
                "干饭提醒！中午好 " + o + "，别忘了一定要按时吃饭午休喵~"
            };
            return pool[_rng.Next(pool.Length)];
        }

        private string PickAfternoonGreeting()
        {
            string o = Owner;
            string[] pool = new string[]
            {
                "下午好，" + o + "！伸个大懒腰，下午也继续稳步前进喵~",
                "下午好呀 " + o + "！你认真工作的样子超厉害的，本喵给你打气！",
                o + " 下午好！有点困的话就摸摸本喵或喝口咖啡提提神吧~",
                "下午好 " + o + "！已经完成一大半啦，再加把劲胜利就在眼前喵！"
            };
            return pool[_rng.Next(pool.Length)];
        }

        private string PickOffWorkGreeting()
        {
            string o = Owner;
            string[] pool = new string[]
            {
                o + "！快到6点下班点啦，准备收拾收拾迎接快乐下班吧~",
                "叮咚！下班倒计时开始啦！" + o + " 今天超棒的，马上解放喵！",
                "耶！快6点啦 " + o + "，辛苦一整天了，准备好下班吃顿好的吧~",
                "下班预警！" + o + " 记得保存好文件，准备开启愉快的晚间时光喵~"
            };
            return pool[_rng.Next(pool.Length)];
        }

        private string PickIdleChat()
        {
            string o = Owner;
            string[] pool = new string[]
            {
                o + " 在忙啥呢？有空点点本喵陪我玩一会儿嘛~",
                "喵呜~ " + o + " 记得喝口水、眨眨眼活动下脖子哦！",
                "好安静呀，" + o + " 摸摸本喵可以增加我们的亲密度喵~",
                "本喵一直守在屏幕里陪着 " + o + " 呢，打开养猫界面看看我吧~",
                o + "，要不要摇摇鼠标看本喵转圈圈，或者喂颗猫粮呀？"
            };
            return pool[_rng.Next(pool.Length)];
        }

        private string PickNeedReminder()
        {
            string o = Owner;
            if (_settings.Hunger < 30f)
                return "喵呜… " + o + "，本喵肚子咕噜叫啦，快去给我喂点猫粮吧~";
            if (_settings.Cleanliness < 30f)
                return o + "，猫砂盆该铲啦！帮我清理一下我会更爱你的喵~";
            if (_settings.Grooming < 35f)
                return o + "，人家毛发有点乱啦，去养猫界面帮我理理发美容吧~";
            return o + " 好久没互动，亲密度在悄悄下降啦，快来陪陪本喵嘛~";
        }

        // ---- Shop, Inventory & Intimacy Economy ----

        public int GetItemCount(ShopItemId id)
        {
            switch (id)
            {
                case ShopItemId.CatFood: return _settings.FoodCount;
                case ShopItemId.CatCan: return _settings.CanCount;
                case ShopItemId.LitterKit: return _settings.LitterKitCount;
                case ShopItemId.Clipper: return _settings.ClipperCount;
                case ShopItemId.SpaKit: return _settings.SpaKitCount;
                default: return 0;
            }
        }

        public void AddItemCount(ShopItemId id, int delta)
        {
            switch (id)
            {
                case ShopItemId.CatFood: _settings.FoodCount = Math.Max(0, _settings.FoodCount + delta); break;
                case ShopItemId.CatCan: _settings.CanCount = Math.Max(0, _settings.CanCount + delta); break;
                case ShopItemId.LitterKit: _settings.LitterKitCount = Math.Max(0, _settings.LitterKitCount + delta); break;
                case ShopItemId.Clipper: _settings.ClipperCount = Math.Max(0, _settings.ClipperCount + delta); break;
                case ShopItemId.SpaKit: _settings.SpaKitCount = Math.Max(0, _settings.SpaKitCount + delta); break;
            }
        }

        public static ShopItemDef GetItemDef(ShopItemId id)
        {
            for (int i = 0; i < ShopItems.Count; i++)
            {
                if (ShopItems[i].Id == id) return ShopItems[i];
            }
            return ShopItems[0];
        }

        public bool TryExchangeIntimacyForCoins(out string feedback)
        {
            if (_settings.Intimacy < EXCHANGE_INTIMACY_COST + 10f)
            {
                feedback = "亲密度需大于 20 才可兑换，先摸摸或喂喂小猫吧~";
                return false;
            }
            _settings.Intimacy = MathUtil.Clamp(_settings.Intimacy - EXCHANGE_INTIMACY_COST, 0f, 100f);
            _settings.Coins += EXCHANGE_COINS_GAIN;
            _settings.Save();
            RaiseChanged();
            feedback = string.Format("兑换成功！消耗 {0:0} 亲密度 → 获得 +{1} 喵币", EXCHANGE_INTIMACY_COST, EXCHANGE_COINS_GAIN);
            return true;
        }

        public bool CanDailyCheckIn()
        {
            return _settings.LastCheckInDate != DateTime.Now.ToString("yyyy-MM-dd");
        }

        public bool TryDailyCheckIn(out string feedback)
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (_settings.LastCheckInDate == today)
            {
                feedback = "今天已经领过每日签到喵币啦，明天再来哦~";
                return false;
            }
            _settings.LastCheckInDate = today;
            _settings.Coins += DAILY_CHECKIN_COINS;
            AddIntimacy(5f);
            _settings.Save();
            RaiseChanged();
            feedback = string.Format("签到成功！{0} 获得 +{1} 喵币 & +5 亲密度！", Owner, DAILY_CHECKIN_COINS);
            return true;
        }

        public bool TryBuyItem(ShopItemId id, out string feedback)
        {
            ShopItemDef def = GetItemDef(id);
            if (_settings.Coins < def.PriceCoins)
            {
                feedback = "喵币不足！需要 " + def.PriceCoins + " 喵币（可用亲密度兑换哦）";
                return false;
            }
            _settings.Coins -= def.PriceCoins;
            AddItemCount(id, 1);
            _settings.Save();
            RaiseChanged();
            feedback = "购买成功！获得「" + def.Name + "」×1（库存: " + GetItemCount(id) + "）";
            return true;
        }

        public bool TryPerformCare(CareActionType action, out string feedback, out string catLine)
        {
            string o = Owner;
            switch (action)
            {
                case CareActionType.FeedFood:
                    return UseShopCareItem(ShopItemId.CatFood,
                        "喂猫粮成功！亲密度 +12，饱食度 +28",
                        "咔嚓咔嚓~ " + o + " 喂的猫粮好香呀喵！",
                        out feedback, out catLine);

                case CareActionType.FeedCan:
                    return UseShopCareItem(ShopItemId.CatCan,
                        "喂猫罐头成功！亲密度 +24，饱食度 +50",
                        "哇！豪华猫罐头！最喜欢 " + o + " 啦喵！！",
                        out feedback, out catLine);

                case CareActionType.ScoopLitter:
                    if (GetItemCount(ShopItemId.LitterKit) > 0)
                    {
                        return UseShopCareItem(ShopItemId.LitterKit,
                            "清香铲屎完成！亲密度 +16，整洁度 +45",
                            "干干净净好清爽！谢谢 " + o + " 帮我铲屎喵~",
                            out feedback, out catLine);
                    }
                    // Free basic scooping always available even if kit stock is 0!
                    AddIntimacy(6f);
                    _settings.Cleanliness = MathUtil.Clamp(_settings.Cleanliness + 24f, 0f, 100f);
                    _settings.Coins += 4;
                    _settings.Save();
                    RaiseChanged();
                    feedback = "基础铲屎完成！亲密度 +6，整洁度 +24，奖励 +4 喵币";
                    catLine = "干净多了！谢谢 " + o + "，买套清香猫砂会更舒服哦~";
                    return true;

                case CareActionType.GroomHaircut:
                    return UseShopCareItem(ShopItemId.Clipper,
                        "理发美容完成！亲密度 +18，毛发蓬松度 +45",
                        "新发型太帅气啦！" + o + " 的理发手艺一流喵~",
                        out feedback, out catLine);

                case CareActionType.BeautySpa:
                    return UseShopCareItem(ShopItemId.SpaKit,
                        "精油保养 SPA 完成！亲密度 +22，整洁/毛发 +35",
                        "软乎乎香喷喷的，快抱抱本喵嘛 " + o + " ~",
                        out feedback, out catLine);

                case CareActionType.PetCat:
                    AddIntimacy(3.5f);
                    _settings.Coins += 2;
                    _settings.Save();
                    RaiseChanged();
                    feedback = "顺毛摸摸成功！亲密度 +3.5，获得 +2 喵币";
                    catLine = "呼噜呼噜~ 被 " + o + " 摸摸头最幸福啦！";
                    return true;

                default:
                    feedback = "";
                    catLine = "";
                    return false;
            }
        }

        private bool UseShopCareItem(ShopItemId id, string okMsg, string line, out string feedback, out string catLine)
        {
            ShopItemDef def = GetItemDef(id);
            if (GetItemCount(id) <= 0)
            {
                feedback = "「" + def.Name + "」库存不足，请先在右侧猫咪商城购买！";
                catLine = "喵？" + Owner + "，家里没有" + def.Name + "啦，去商城买点吧~";
                return false;
            }
            AddItemCount(id, -1);
            AddIntimacy(def.IntimacyGain);
            _settings.Hunger = MathUtil.Clamp(_settings.Hunger + def.HungerGain, 0f, 100f);
            _settings.Cleanliness = MathUtil.Clamp(_settings.Cleanliness + def.CleanGain, 0f, 100f);
            _settings.Grooming = MathUtil.Clamp(_settings.Grooming + def.GroomGain, 0f, 100f);
            _settings.Save();
            RaiseChanged();
            feedback = okMsg;
            catLine = line;
            return true;
        }

        public void AddIntimacy(float delta)
        {
            _settings.Intimacy = MathUtil.Clamp(_settings.Intimacy + delta, 0f, 100f);
            RaiseChanged();
        }

        private void RaiseChanged()
        {
            if (StateChanged != null) StateChanged();
        }
    }
}
