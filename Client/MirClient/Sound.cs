using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework.Audio;

namespace MirClient;

/// <summary>
/// 台湾 <c>Client\SoundUtil.pas</c>（248 行）的点对点 C# 实现。
///
/// 唯一依据：
///   @30-33   BGM 四个路径常量
///   @35-147  音效索引常量（逐值照抄，含台湾自己注释掉未启用的 s_powerup_* / s_die_* 等）
///   @155-181 LoadSoundList
///   @183-195 PlaySound
///   @197-207 PlayBGM
///   @209-214 SilenceSound
///   @216-233 ItemClickSound
///   @235-242 ItemUseSound
///
/// 素材：<c>Data\wav\*.wav</c>（台湾原版 544 个）+ <c>Data\wav\sound.lst</c>（index → 相对路径）。
/// 台湾 <c>SoundList[idx]</c> 存的是 <c>wav\N.wav</c> 这种相对 exe 的路径，本地 exe 旁素材根是 Data，
/// 所以把 <c>wav\</c> 前缀原样保留、整体挂到 Data 下（<c>Data\wav\N.wav</c>），语义不变。
///
/// 说明（照台湾原样，不改）：
///   1. 台湾 <c>Sound.EffectFile(..., FALSE, FALSE)</code> 是非循环一次性播放；
///      <c>PlayBGM</c> 走 <c>EffectFile(..., TRUE, FALSE)</c> 循环通道，本地用 IsLooped 实例等价。
///   2. <c>ItemClickSound</c> 的 <c>24, 26</c> 分支原文是 <c>pos('', std.Name) &gt; 0</c>（两个空串），
///      恒为 0，因此该分支实际永远落 <c>s_click_armring</c>；<c>s_click_grobes</c> 在该函数里是死分支。
///      已按原文照抄，不做「修好它」的改动。
/// </summary>
public sealed class SoundSystem : IDisposable
{
    // ======== SoundUtil.pas@30-33 BGM（PlayBGM 通道，循环） ========
    public const string bmg_intro = "wav\\log-in-long2.wav";
    public const string bmg_select = "wav\\sellect-loop2.wav";
    public const string bmg_field = "wav\\Field2.wav";
    public const string bmg_gameover = "wav\\game over2.wav";

    // ======== SoundUtil.pas@35-32 脚步（走/跑 × 左/右 × 地面材质） ========
    public const int s_walk_ground_l = 1;
    public const int s_walk_ground_r = 2;
    public const int s_run_ground_l = 3;
    public const int s_run_ground_r = 4;
    public const int s_walk_stone_l = 5;
    public const int s_walk_stone_r = 6;
    public const int s_run_stone_l = 7;
    public const int s_run_stone_r = 8;
    public const int s_walk_lawn_l = 9;
    public const int s_walk_lawn_r = 10;
    public const int s_run_lawn_l = 11;
    public const int s_run_lawn_r = 12;
    public const int s_walk_rough_l = 13;
    public const int s_walk_rough_r = 14;
    public const int s_run_rough_l = 15;
    public const int s_run_rough_r = 16;
    public const int s_walk_wood_l = 17;
    public const int s_walk_wood_r = 18;
    public const int s_run_wood_l = 19;
    public const int s_run_wood_r = 20;
    public const int s_walk_cave_l = 21;
    public const int s_walk_cave_r = 22;
    public const int s_run_cave_l = 23;
    public const int s_run_cave_r = 24;
    public const int s_walk_room_l = 25;
    public const int s_walk_room_r = 26;
    public const int s_run_room_l = 27;
    public const int s_run_room_r = 28;
    public const int s_walk_water_l = 29;
    public const int s_walk_water_r = 30;
    public const int s_run_water_l = 31;
    public const int s_run_water_r = 32;

    // ======== SoundUtil.pas@69-76 命中（按武器 StdMode 分组） ========
    public const int s_hit_short = 50;
    public const int s_hit_wooden = 51;
    public const int s_hit_sword = 52;
    public const int s_hit_do = 53;
    public const int s_hit_axe = 54;
    public const int s_hit_club = 55;
    public const int s_hit_long = 56;
    public const int s_hit_fist = 57;

    // ======== SoundUtil.pas@78-83 被击（武器相撞） ========
    public const int s_struck_short = 60;
    public const int s_struck_wooden = 61;
    public const int s_struck_sword = 62;
    public const int s_struck_do = 63;
    public const int s_struck_axe = 64;
    public const int s_struck_club = 65;

    // ======== SoundUtil.pas@85-93 被击（肉/甲细分） ========
    public const int s_struck_body_sword = 70;
    public const int s_struck_body_axe = 71;
    public const int s_struck_body_longstick = 72;
    public const int s_struck_body_fist = 73;
    public const int s_struck_armor_sword = 80;
    public const int s_struck_armor_axe = 81;
    public const int s_struck_armor_longstick = 82;
    public const int s_struck_armor_fist = 83;

    // ======== SoundUtil.pas@104-118 挖矿/机关/UI ========
    public const int s_strike_stone = 91;
    public const int s_drop_stonepiece = 92;
    public const int s_rock_door_open = 100;
    public const int s_meltstone = 101;
    public const int s_intro_theme = 102;
    public const int s_main_theme = 102;      // 原文 @110 s_main_theme = 102，与 s_intro_theme 同值
    public const int s_norm_button_click = 103;
    public const int s_rock_button_click = 104;
    public const int s_glass_button_click = 105;
    public const int s_money = 106;
    public const int s_eat_drug = 107;
    public const int s_click_drug = 108;
    public const int s_spacemove_out = 109;
    public const int s_spacemove_in = 110;

    // ======== SoundUtil.pas@120-127 物品点击 ========
    public const int s_click_weapon = 111;
    public const int s_click_armor = 112;
    public const int s_click_ring = 113;
    public const int s_click_armring = 114;
    public const int s_click_necklace = 115;
    public const int s_click_helmet = 116;
    public const int s_click_grobes = 117;
    public const int s_itmclick = 118;

    // ======== SoundUtil.pas@129-130 交易 ========
    public const int s_deal_additem = 125;
    public const int s_deal_delitem = 126;

    // ======== SoundUtil.pas@132-145 技能/性别 ========
    public const int s_yedo_man = 130;
    public const int s_yedo_woman = 131;
    public const int s_longhit = 132;
    public const int s_widehit = 133;
    public const int s_rush_l = 134;
    public const int s_rush_r = 135;
    public const int s_firehit_ready = 136;
    public const int s_firehit = 137;
    public const int s_crosshit = 140;
    public const int s_man_struck = 138;
    public const int s_wom_struck = 139;
    public const int s_man_die = 144;
    public const int s_wom_die = 145;

    private readonly string _baseDir;   // exe 目录（台湾的「程序当前目录」）
    private readonly string _dataDir;   // exe\Data，wav 素材根
    private readonly List<string> _list = new List<string>();
    private readonly Dictionary<int, SoundEffect> _cache = new Dictionary<int, SoundEffect>();
    private readonly Dictionary<string, SoundEffect> _bgmCache = new Dictionary<string, SoundEffect>();

    private SoundEffectInstance _bgm;
    private long _cacheBytes;
    private const long CACHE_LIMIT = 128L * 1024 * 1024;

    /// <summary>台湾 <c>BoPlaySoundEffect</c>（全局音效开关）。</summary>
    public bool Enabled = true;

    /// <summary>台湾 <c>SoundUtil.pas@12 CurVolume</c>，原样保留（供后续音量设置使用）。</summary>
    public int CurVolume;

    public SoundSystem(string baseDir, string dataDir)
    {
        _baseDir = baseDir;
        _dataDir = dataDir;
    }

    /// <summary>已载入的索引表长度（= SoundUtil.SoundList.Count）。</summary>
    public int SoundListCount => _list.Count;

    /// <summary>
    /// <c>SoundUtil.pas@155-181 LoadSoundList</c>：读取 <c>wav\sound.lst</c>。
    /// 跳过 <c>;</c> 注释行；按 <c>GetValidStr3(str, data, [':',' ',#9])</c> 拆出「索引 : 路径」；
    /// <c>if n &gt; idx</c> 时先补 <c>n-Count</c> 个空串再 Add，所以索引可以不连续、允许空槽。
    /// </summary>
    public void LoadSoundList(string lstName = "wav\\sound.lst")
    {
        _list.Clear();
        string full = Resolve(lstName);
        if (!File.Exists(full))
        {
            Log("[Snd] sound.lst 缺失: " + full);
            return;
        }

        // 台湾 TStringList.LoadFromFile 默认按 ANSI 读，这里对齐 cp936
        string[] lines;
        try { lines = File.ReadAllLines(full, Encoding.GetEncoding(936)); }
        catch { lines = File.ReadAllLines(full, Encoding.Default); }

        int idx = 0;
        foreach (string raw in lines)
        {
            string s = raw.Trim();
            if (s.Length == 0) continue;                   // @167 if str <> ''
            if (s[0] == ';') continue;                     // @168 if str[1] = ';'
            int p = s.IndexOfAny(new[] { ':', ' ', '\t' });
            if (p <= 0) continue;
            string head = s.Substring(0, p).Trim();
            string tail = s.Substring(p + 1).Trim();
            if (tail.Length == 0) continue;                // 空槽行（如 `10321:`），补位由后续 n 推进
            int n = StrToInt(head);
            if (n <= idx) continue;                        // @171 if n > idx
            int pad = n - _list.Count;                     // @172-173 补空串
            for (int k = 0; k < pad; k++) _list.Add("");
            _list.Add(tail);                               // @174
            idx = n;                                       // @175
        }

        Log($"[Snd] sound.lst 载入 {_list.Count} 项 ({Path.GetFileName(full)})");
    }

    /// <summary>
    /// <c>SoundUtil.pas@183-195 PlaySound</c>：
    /// <c>BoPlaySoundEffect</c> 且 <c>0 &lt;= idx &lt; Count</c> 且槽非空且文件存在才播；异常吞掉。
    /// </summary>
    public bool Play(int idx)
    {
        if (!Enabled) return false;
        if (idx < 0 || idx >= _list.Count) return false;
        string rel = _list[idx];
        if (rel.Length == 0) return false;

        SoundEffect se = GetEffect(idx, rel);
        if (se == null) return false;
        bool ok;
        try { ok = se.Play(1f, 0f, 0f); }
        catch (Exception ex)
        {
            if (_failLogged.Add(idx)) Log($"[Snd] 播放异常 idx={idx} {rel} {ex.GetType().Name}");
            return false;
        }
        if (!ok)
        {
            if (_failLogged.Add(idx)) Log($"[Snd] 播放被拒 idx={idx} {rel}（音源已满）");
        }
        else if (_okLogged.Add(idx))
            Log($"[Snd] 播放 idx={idx} {rel}");
        return ok;
    }

    private readonly HashSet<int> _okLogged = new HashSet<int>();
    private readonly HashSet<int> _failLogged = new HashSet<int>();

    /// <summary>
    /// <c>SoundUtil.pas@197-207 PlayBGM</c>：<c>EffectFile(wavname, TRUE, FALSE)</c> = 循环。
    /// 同一时刻只保留一条 BGM 实例（台湾 <c>Sound</c> 引擎自身按名字复用缓冲区）。
    /// </summary>
    public void PlayBgm(string wavname, bool loop = true)
    {
        // 台湾 SoundUtil.pas@197-207 PlayBGM 里**没有** BoPlaySoundEffect 判断：
        // 音效开关只管 PlaySound，不拦 BGM。此前本地在这里加了 if (!Enabled) return，
        // 属偏离原文（表现为「关掉音效后切场景不再播 BGM」），已按原文去掉。
        if (string.IsNullOrEmpty(wavname)) return;

        string full = Resolve(wavname);
        if (!File.Exists(full)) return;

        SoundEffect se;
        if (!_bgmCache.TryGetValue(full, out se))
        {
            se = DecodeFile(full);
            if (se == null) return;
            _bgmCache[full] = se;
        }

        try
        {
            _bgm?.Stop();
            _bgm?.Dispose();
            _bgm = se.CreateInstance();
            _bgm.IsLooped = loop;
            _bgm.Play();
            Log($"[Snd] BGM 播放 {Path.GetFileName(full)} loop={loop}");
        }
        catch (Exception ex)
        {
            Log("[Snd] BGM 播放失败 " + Path.GetFileName(full) + ": " + ex.Message);
        }
    }

    /// <summary><c>SoundUtil.pas@209-214 SilenceSound</c>：<c>Sound.Clear</c>。</summary>
    public void SilenceSound()
    {
        try
        {
            if (_bgm != null && _bgm.State == Microsoft.Xna.Framework.Audio.SoundState.Playing)
                Log("[Snd] BGM 停止");
            _bgm?.Stop();
        }
        catch { }
    }

    /// <summary>
    /// <c>SoundUtil.pas@216-233 ItemClickSound</c>。逐分支照抄：
    /// 0→药水；5,6→武器；10,11→衣服(甲)；22,23→戒指；24,26→（原文 pos('',Name) 恒假）臂环；19,20,21→项链；15→头盔；else→通用。
    /// </summary>
    public void ItemClickSound(int stdMode, string name)
    {
        switch (stdMode)
        {
            case 0: Play(s_click_drug); break;
            case 5:
            case 6: Play(s_click_weapon); break;
            case 10:
            case 11: Play(s_click_armor); break;
            case 22:
            case 23: Play(s_click_ring); break;
            case 24:
            case 26:
                // 台湾原文：if (pos('', std.Name) > 0) or (pos('', std.Name) > 0) then …
                // 两个查找串在源码里就是空串（raw bytes 实证），恒为假 → 永远走 else。
                Play(s_click_armring);
                break;
            case 19:
            case 20:
            case 21: Play(s_click_necklace); break;
            case 15: Play(s_click_helmet); break;
            default: Play(s_itmclick); break;
        }
    }

    /// <summary><c>SoundUtil.pas@235-242 ItemUseSound</c>：0→药水；1,2→吃药用；其他不响。</summary>
    public void ItemUseSound(int stdMode)
    {
        switch (stdMode)
        {
            case 0: Play(s_click_drug); break;
            case 1:
            case 2: Play(s_eat_drug); break;
        }
    }

    // ---------- 内部 ----------

    private SoundEffect GetEffect(int idx, string rel)
    {
        SoundEffect se;
        if (_cache.TryGetValue(idx, out se)) return se;

        string full = Resolve(rel);
        if (!File.Exists(full)) return null;          // @188 if FileExists(SoundList[idx])

        se = DecodeFile(full);
        if (se == null) return null;

        if (_cacheBytes > CACHE_LIMIT)
        {
            foreach (var kv in _cache) { try { kv.Value.Dispose(); } catch { } }
            _cache.Clear();
            _cacheBytes = 0;
        }

        _cache[idx] = se;
        try { _cacheBytes += new FileInfo(full).Length; } catch { }
        return se;
    }

    private SoundEffect DecodeFile(string full)
    {
        try
        {
            using (FileStream fs = File.OpenRead(full))
                return SoundEffect.FromStream(fs);
        }
        catch (Exception ex)
        {
            // 台湾 @189-192 是 try/except 静默吞掉；本地留一条日志便于取证，行为等价（不抛、不坠）
            Log("[Snd] wav 载入失败 " + Path.GetFileName(full) + ": " + ex.GetType().Name + " " + ex.Message);
            return null;
        }
    }

    /// <summary>
    /// 台湾 <c>SoundList[idx]</c> 值形如 <c>wav\N.wav</c>（相对 exe）。本地把整段 <c>wav\</c> 目录挂在 Data 下。
    /// </summary>
    private string Resolve(string rel)
    {
        string n = rel.Replace('/', '\\').TrimStart('.', '\\');
        if (n.StartsWith("wav\\", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(_dataDir, n);
        return Path.Combine(_baseDir, n);
    }

    private static int StrToInt(string s)
    {
        int v = 0;
        foreach (char c in s)
        {
            if (c >= '0' && c <= '9') v = v * 10 + (c - '0');
            else break;
        }
        return v;
    }

    private static void Log(string msg)
    {
        try
        {
            File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "mirclient.log"),
                $"[{DateTime.Now:HH:mm:ss}] {msg}\r\n");
        }
        catch { }
    }

    public void Dispose()
    {
        try { _bgm?.Stop(); _bgm?.Dispose(); } catch { }
        _bgm = null;
        foreach (var kv in _cache) { try { kv.Value.Dispose(); } catch { } }
        _cache.Clear();
        foreach (var kv in _bgmCache) { try { kv.Value.Dispose(); } catch { } }
        _bgmCache.Clear();
    }
}
