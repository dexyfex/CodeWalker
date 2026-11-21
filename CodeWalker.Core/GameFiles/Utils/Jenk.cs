using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CodeWalker.GameFiles
{

    public sealed class JenkHash
    {
        public JenkHashInputEncoding Encoding { get; set; }
        public string Text { get; set; }
        public int HashInt { get; set; }
        public uint HashUint { get; set; }
        public string HashHex { get; set; }

        public JenkHash(string text, JenkHashInputEncoding encoding)
        {
            Encoding = encoding;
            Text = text;
            HashUint = GenHash(text, encoding);
            HashInt = (int)HashUint;
            HashHex = "0x" + HashUint.ToString("X");
        }


        public static uint GenHash(string text, JenkHashInputEncoding encoding)
        {
            uint h = 0;
            byte[] chars;

            switch (encoding)
            {
                default:
                case JenkHashInputEncoding.UTF8:
                    chars = UTF8Encoding.UTF8.GetBytes(text);
                    break;
                case JenkHashInputEncoding.ASCII:
                    chars = ASCIIEncoding.ASCII.GetBytes(text);
                    break;
            }

            for (uint i = 0; i < chars.Length; i++)
            {
                h += chars[i];
                h += (h << 10);
                h ^= (h >> 6);
            }
            h += (h << 3);
            h ^= (h >> 11);
            h += (h << 15);

            return h;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static byte ToLower(char c)
        {
            return ToLower((byte)c);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static byte ToLower(byte c)
        {
            return ('A' <= c && c <= 'Z') ? (byte)(c | 0x20) : c;
        }

        public static uint GenHash(ReadOnlySpan<char> text)
        {
            if (text.IsEmpty)
                return 0;
            uint h = 0;
            foreach(var c in text)
            {
                h += (byte)c;
                h += (h << 10);
                h ^= (h >> 6);
            }
            h += (h << 3);
            h ^= (h >> 11);
            h += (h << 15);

            return h;
        }

        public static uint GenHash(ReadOnlySpan<byte> data)
        {
            uint h = 0;
            foreach(var b in data)
            {
                h += b;
                h += (h << 10);
                h ^= (h >> 6);
            }
            h += (h << 3);
            h ^= (h >> 11);
            h += (h << 15);
            return h;
        }

        public static uint GenHashLower(ReadOnlySpan<char> text)
        {
            uint h = 0;
            foreach (var c in text)
            {
                h += ToLower(c);
                h += h << 10;
                h ^= h >> 6;
            }
            h += h << 3;
            h ^= h >> 11;
            h += h << 15;

            return h;
        }

    }

    public enum JenkHashInputEncoding
    {
        UTF8 = 0,
        ASCII = 1,
    }


    public sealed class JenkIndMatch
    {
        public string Hash { get; set; }
        public string Value { get; set; }
        public double Score { get; set; }

        public JenkIndMatch(string hash, string val)
        {
            Hash = hash;
            Value = val;
            CalculateScore();
        }

        public void CalculateScore()
        {

            int wordlength = 0;
            int wordrank = 0;

            string okwordsymbs = " _-.";
            string goodwordsymbs = "_";

            for (int i = 0; i < Value.Length; i++)
            {
                char c = Value[i];

                bool wordchar = (char.IsLetter(c) || char.IsDigit(c) || goodwordsymbs.Contains(c));

                if (wordchar)
                {
                    wordlength++;
                }
                else if (okwordsymbs.Contains(c))
                {
                    //wordlength++; //don't add this to the score, but allow it to continue the chain
                }
                else
                {
                    if (wordlength > 2)
                    {
                        wordrank += wordlength; //linear word increment, ignoring 1-2char matches
                    }
                    wordlength = 0;
                }

                //wordrank += wordlength; //each sequential letter in a word contributes more to the rank, ie. 1+2+3+4+...
            }
            if (wordlength > 2)
            {
                wordrank += wordlength; //linear word increment, ignoring 1-2char matches
            }


            if (Value.Length > 0)
            {
                //the max value for a given length when 1+2+3+4+5+..n = n(n+1)/2
                //double n = (double)Value.Length;
                //double maxscore = n * (n + 1.0) * 0.5;

                double n = (double)Value.Length;
                Score = (((double)wordrank) / n);
                //Score = (((double)wordrank));
            }
            else
            {
                Score = 0.0;
            }

        }

        public override string ToString()
        {
            return string.Format("{0} -> {1}   ({2:0.##})", Hash, Value, Score);
        }
    }

    public sealed class JenkIndProblem
    {
        public string Filename { get; set; }
        public string Excuse { get; set; }
        public int Line { get; set; }

        public JenkIndProblem(string filepath, string excuse, int line)
        {
            Filename = Path.GetFileName(filepath);
            Excuse = excuse;
            Line = line;
        }
        public override string ToString()
        {
            return string.Format("{0} : {1} at line {2}", Filename, Excuse, Line);
        }
    }


    public readonly ref struct WriteLock : IDisposable
    {
        private readonly ReaderWriterLockSlim _lock;
        public WriteLock(ReaderWriterLockSlim lockSlim)
        {
            lockSlim.EnterWriteLock();
            this._lock = lockSlim;
        }

        public readonly void Dispose()
        {
            _lock.ExitWriteLock();
        }
    }

    public readonly ref struct ReadLock : IDisposable
    {
        private readonly ReaderWriterLockSlim _lock;
        public ReadLock(ReaderWriterLockSlim lockSlim)
        {
            lockSlim.EnterReadLock();
            this._lock = lockSlim;
        }

        public readonly void Dispose()
        {
            _lock.ExitReadLock();
        }
    }

    public static class JenkIndex
    {
        public static readonly Dictionary<uint, string> Index = new Dictionary<uint, string>();
        private static readonly ReaderWriterLockSlim lockSlim = new ReaderWriterLockSlim(LockRecursionPolicy.NoRecursion);

        static JenkIndex()
        {
            AddAnimEventEntries();
        }

        public static void Clear()
        {
            using(new WriteLock(lockSlim))
            {
                Index.Clear();
            }
        }

        public static bool Ensure(string str, uint hash)
        {
            if (hash == 0)
                return true;

            using (new ReadLock(lockSlim))
            {
                if (Index.ContainsKey(hash))
                {
                    return true;
                }
            }

            using(new WriteLock(lockSlim))
            {
                if (Index.TryAdd(hash, str))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool Ensure(ReadOnlySpan<char> str, uint hash)
        {
            if (hash == 0)
                return true;

            using (new ReadLock(lockSlim))
            {
                if (Index.ContainsKey(hash))
                {
                    return true;
                }
            }

            using (new WriteLock(lockSlim))
            {
                ref var value = ref CollectionsMarshal.GetValueRefOrAddDefault(Index, hash, out var exists);
                if (exists)
                {
                    return true;
                }

                value = str.ToString();
            }
            return false;
        }

        public static bool Ensure(string str)
        {
            return Ensure(str, JenkHash.GenHash(str));
        }

        public static bool Ensure(ReadOnlySpan<char> str)
        {
            return Ensure(str, JenkHash.GenHash(str));
        }

        public static bool EnsureLower(string str)
        {
            return EnsureLower(str.AsSpan());
        }

        /// <summary>
        /// Indexes the lowercased string under its hash. The lowercased form must be stored (not the
        /// original casing), because XML export prints the stored string and import hashes it as-is:
        /// storing "EXIT" under hash("exit") would re-import as hash("EXIT").
        /// </summary>
        public static bool EnsureLower(ReadOnlySpan<char> str)
        {
            var hash = JenkHash.GenHashLower(str);
            if (hash == 0)
                return true;

            using (new ReadLock(lockSlim))
            {
                if (Index.ContainsKey(hash))
                {
                    return true;
                }
            }

            using (new WriteLock(lockSlim))
            {
                ref var value = ref CollectionsMarshal.GetValueRefOrAddDefault(Index, hash, out var exists);
                if (exists)
                {
                    return true;
                }

                // Lowercase exactly like GenHashLower does (ASCII only), so GenHash(value) == hash.
                Span<char> lower = str.Length <= 256 ? stackalloc char[str.Length] : new char[str.Length];
                for (int i = 0; i < str.Length; i++)
                {
                    var c = str[i];
                    lower[i] = c is >= 'A' and <= 'Z' ? (char)(c | 0x20) : c;
                }
                value = new string(lower);
            }
            return false;
        }

        public static string GetString(uint hash)
        {
            using(new ReadLock(lockSlim))
            {
                if (Index.TryGetValue(hash, out var res))
                {
                    return res;
                }
            }

            return hash.ToString();
        }
        public static string TryGetString(uint hash)
        {
            using(new ReadLock(lockSlim))
            {
                if (Index.TryGetValue(hash, out var res))
                {
                    return res;
                }
            }

            return string.Empty;
        }

        public static string[] GetAllStrings()
        {
            using(new ReadLock(lockSlim))
            {
                return [.. Index.Values];
            }
        }

        public static HashSet<string> AnimEvents = new HashSet<string>
        {
            "A_START",
            "FULLSCREEN_END",
            "A_SYNC_1",
            "A_SYNC_2",
            "A_SYNC_3",
            "A_SYNC_4",
            "A_SYNC_5",
            "A_TV_OFF",
            "B_TV_ON",
            "IslandScreen",
            "IntelLockedScreen",
            "MAKE_ANIMGLASS_VISIBLE",
            "PUT_DOWN_BOTTLE",
            "PUT_DOWN_FLUTE",
            "PICK_UP_BOTTLE",
            "PICK_UP_CIGAR",
            "PUT_DOWN_CIGAR",
            "CREATE_LIGHTER",
            "DESTROY_LIGHTER",
            "BEGIN_EXHALE",
            "BEGIN_INHALE",
            "CongratsSplash",
            "forehead_blood",
            "armed",
            "attachTablet",
            "BEAT_LOOP_MARKER",
            "BLEND_OUT",
            "BLOCK_INTERRUPT",
            "BLENDOUT",
            "BLENDOUT_CAM",
            "BOARD_SWAP_1",
            "BOARD_SWAP_2",
            "BottleDetach",
            "BREAK_OUT",
            "BREAKOUT",
            "Breakout",
            "BREAKOUT_FINISH",
            "Cam_End",
            "CAN_BREAKOUT_FOR_BETTING",
            "CAN_EARLY_OUT_FOR_MOVEMENT",
            "cart_cash_dissapear",
            "early_out",
            "TRIGGER_DAMAGE_VFX",
            "CASH_APPEAR",
            "CHANGE_CLOTHES",
            "CREATE",
            "Create",
            "Delete",
            "CREATE_REMOTE",
            "CREATE_WEAPON",
            "Create_Peyote",
            "CREATE_PROP",
            "Destroy_Peyote",
            "Create_whiskey_bottle",
            "CreateObject",
            "DELETE",
            "DESTROY_REMOTE",
            "Detach",
            "DetachCup",
            "door",
            "DRAW_GUN",
            "Drink_sfx",
            "DROP_BALL",
            "EARLYEXIT",
            "ENDS_IN_RUN",
            "ENDS_IN_WALK",
            "EXHALE",
            "EXIT",
            "EXIT_INTERRUPT",
            "FlareActivate",
            "FX_TURN_ON",
            "FX_TURN_OFF",
            "GOLD_APPEAR",
            "GOLD_DISAPPEAR",
            "GripBottle",
            "GripCash_L",
            "GripCash_M",
            "GripCash_S",
            "halfdoughnut",
            "HandContactWithDoor",
            "Alternate_Walk_Finished",
            "PUNCHREACHT",
            "START_CUTSCENE",
            "DROP",
            "HIDE_PHONE",
            "Drink_Sfx",
            "last_piercing",
            "Trevor_Damage",
            "Michael_Damage",
            "1stPunch",
            "2ndPunch",
            "Michael_Fucked",
            "default_loop_position",
            "HideCards",
            "HideCard",
            "HideChips",
            "HideChip",
            "Interrupt",
            "Interruptible",
            "Jam",
            "Left",
            "LIGHTS_ON",
            "leg_shotwound",
            "Load_Interior",
            "fade",
            "basement_shot_beginning",
            "Image_Switch_01",
            "IMage_Switch_02",

            "looted",
            "MASK",
            "NVOFF",
            "NVON",
            "OpenBottle",
            "PHONE_APPEAR",
            "PHONE_DISAPPEAR",
            "Pick_Up_Deck",
            "PickupBottle",
            "PlaceBet",
            "PlaceMaxBet",
            "Prop_Detach",
            "Put_Down_Deck",
            "Ragdoll",
            "RELEASE",
            "ReleaseBottle",
            "ReleaseCash",
            "RELEASE_PROP",
            "RELEASE_CASH_DESTROY",
            "MARKER_SCALEFORM",
            "FOTOS_SCALEFORM",
            "MAP_SCALEFORM",
            "LOOP_EVENT",
            "Right",
            "SceneComplete",
            "scr_xs_beer_chug",
            "scr_xs_celebration",
            "scr_xs_champagne_spray",
            "scr_xs_confetti_burst",
            "scr_xs_money_rain_celeb",
            "ShowCards",
            "ShowCard",
            "ShowChips",
            "ShowChip",
            "SHOWUI",
            "SpinButton",
            "SpinLever",
            "START",
            "START_CAM",
            "Stop",
            "Swap_Bottle_Open",
            "THROW_BBALL",
            "vfx_arc_pour_out_start",
            "vfx_arc_pour_out_end",

            "vfx_ba_club_bottle_pour_start",
            "vfx_ba_club_bottle_pour_stop",
            "vfx_sec_drink_pour_start",
            "vfx_sec_drink_pour_stop",
            "vfx_xs_beer_chug_start",
            "vfx_xs_beer_chug_stop",
            "vfx_xs_champagne_spray_celeb_start",
            "vfx_xs_champagne_spray_celeb_stop",
            "vfx_xs_confetti_fire",
            "vfx_xs_raining_cash_celeb_start",
            "vfx_xs_raining_cash_celeb_stop",
            "vfx_xs_raining_cash_start",
            "vfx_xs_raining_cash_stop",
            "vfx_tun_angle_grind_start",
            "vfx_tun_angle_grind_stop",
            "Take_Photo",
            "COUNTDOWN",
            "SHITS_REAL",
            "ALLOW_MP_GESTURE",
            "MP_M_Freemode_01_Mask_On",
            "MP_M_Freemode_01^1_Mask_On",
            "MP_M_Freemode_01^2_Mask_On",
            "CASH",
            "RULES",
            "EVERYTHING",
            "AROUND_ME",
            "KABOOM",
            "TREVOT_WET",
            "TIME_ADVANCE",
            "ALARM_OFF",
            "ALARM_ON",
            "hide_bike",
            "brucie_shot",
            "On",
            "Off",
            "Active",
            "PROBABILITY",
            "BOGDAN_GRAPHIC",
            "1 player",
            "vfx_tun_dig_dirt_left_start",
            "vfx_tun_dig_dirt_right_start",
            "vfx_tun_dig_dirt_forward_start",
            "vfx_sec_drink_pour_start",
            "vfx_sec_drink_pour_stop",
            "vfx_ba_club_bottle_pour_start",
            "vfx_ba_club_bottle_pour_stop",
            "vfx_xs_lighter_sparks",
            "vfx_xs_lighter_flame_start",
            "vfx_xs_lighter_flame_stop",
            "vfx_xs_cig_smoke_start",
            "vfx_xs_cig_smoke_exhale",
            "vfx_xs_cig_smoke_stop",
            "Outfit",
            "vfx_tun_sandbox_burnout_start",
            "scr_tn_meet_sandbox_burnout_smoke",
            "vfx_tun_sandbox_burnout_stop",
            "TurnOnBrakeLights",
            "TurnOffBrakeLights",
            "AVON_LAPTOP_ON",
            "AVON_LAPTOP_OFF",
            "CLIFFORD_START",
            "RUSSIA",
            "KOREA",
            "IRAN",
            "CHINA",
            "DATA_BREACHES",
            "DATA_COURIER",
            "FOUR_VANS",
            "CAR_LOCATION",
            "NOOSE_FARM",
            "LESTER_LAPTOP_ON",
            "BinkSync_01",
            "BinkSync_02",
            "BinkSync_03",
            "BinkSync_04",
            "BinkSync_05",
            "BinkSync_06",
            "BinkSync_07",
            "BinkSync_08",
            "BinkSync_09",
            "BinkSync_10",

            "BinkSync_11",
            "BinkSync_12",
            "BinkSync_13",
            "BinkSync_14",
            "BinkSync_15",
            "BinkSync_16",
            "BinkSync_17",
            "BinkSync_18",
            "BinkSync_19",
            "BinkSync_20",
            "BinkSync_21",
            "BinkSync_22",
            "BinkSync_23",
            "BinkSync_24",
            "BinkSync_25",
            "BINK_1",
            "START_TRIP",
            "MAX_TRIP",
            "NO_DISTORT",
            "Start_Music",
            "TC_OFF",
            "TC_ON",
            "TC.65 OFF",
            "CueMusic",
            "gear_up_animate",
            "gear_up_instant",
            "showped",
            "Fire",
            "cough",
            "Gun_Shot",
            "Return_To_Rag_Doll",
            "END_TRIP",
            "BINK_2",
            "BINK_3",
            "BINK_4",
            "vibrate",
            "TruckExplosion",
            "start_track",
            "Heist4CameraFlash",
            "Heist4CameraFlash2",
            "Heist4CameraFlash3",
            "MRS_R_LAPTOP_ON",
            "PORT_SCREEN",
            "MISSILE_SCREEN",
            "SUB_Plan01",
            "SUB_Plan02",
            "AGENT_ULP",
            "AVENGER",
            "DetachCan",
            "sex_bounce",
            "LSIA",
            "START_CS",
            "START_AUDIO",
            "WeaponAppear",
            "activate_upperbody",
            
            "LESTER_LAPTOP_STROMBERG",
            "STROMBERG",
            "STROMBERG_LOCATION",
            "LESTER_LAPTOP_FINAL",
            "LESTER_LAPTOP_OFF",
            "INT2_IMANI_DT1_3",
            "INT3_IMANI_DT2",
            "INT2_IMANI_DT1_2",
            "vfx_sec_weed_smoke_stop",
            "vfx_sec_weed_smoke_start",
            "vfx_sec_weed_smoke_exhale_start",
            "AGY_IG5_DIALOGUE",
            "HELICOPTERS",
            "SCREENS_OFF",
            "CALL_START",
            "CALL_CONNECTED",
            "CALL_END",
            "DELETE_VALUABLE",
            "WalkInterruptible",
            "HIT",
            "PlanningScreen",
            "LoadingScreen",
            "Island2Screen",
            "ElRubioScreen",
            "OperationsScreen",
            "PeriscopeOverlay",
            "Swap_Poster",
            "vfx_sec_weed_lighter_start",
            "vfx_sec_weed_lighter_stop",
            "vfx_sec_weed_smoke_start",
            "vfx_sec_weed_smoke_stop",
            "vfx_sec_weed_smoke_ls_start",
            "vfx_sec_weed_smoke_ls_stop",
            "vfx_sec_weed_smoke_exhale_start",
            "vfx_sec_weed_smoke_inhale",
            "photoflash_1",
            "photoflash_2",
            "photoflash_3",
        };

        public static void AddAnimEventEntries()
        {
            Debug.WriteLine("Adding AnimEventEntries");
            foreach (var ev in AnimEvents)
            {
                Ensure(ev);
                EnsureLower(ev);
            }
        }

    }


}
