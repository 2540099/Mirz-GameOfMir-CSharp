using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace MirClient;

/// <summary>
/// 游戏场景（<c>Myself &lt;&gt; nil</c>）内的台湾下行协议落地。
///
/// 【原文】E:\台湾小火炬\GameOfMir\Source\Client\ClMain.pas
///   @4008-4016  if MapMoving then begin if msg.Ident = SM_CHANGEMAP then ... ; exit; end
///   @4018-4021  if msg.Ident = SM_DAYCHANGING then begin pDayBrightCheck^ := msg.Param; pDarkLevelCheck^ := msg.Tag; end
///   @4023-5311  case msg.Ident of  —— 150 个 SM_* 分支
///   @5307-5309  else DScreen.AddSysMsg(IntToStr(Ident) + ' : ' + body)
///   @5313-5314  if Pos('#', datablock) &gt; 0 then DScreen.AddSysMsg(datablock)
///
/// 每一条分支都按原文的字段来源（msg.Recog / Param / Tag / Series / body）与作用对象实现，
/// 不做"看起来成功"的本地推进：没有服务端回包就不会有任何状态变化。
/// </summary>
public partial class Game1
{
    // ================= 游戏场景状态（台湾 ClMain.pas 的全局变量）=================

    /// <summary>台湾 PlayScene 的 Actor 列表，键 = msg.Recog（server object id）。</summary>
    private readonly Dictionary<int, RemoteActor> _actors = new();

    /// <summary>台湾 Myself.RecogId（SM_LOGON 下发）。</summary>
    private int _myRecog = -1;

    /// <summary>台湾 MapMoving：整屏对象清完之前只认 SM_CHANGEMAP。</summary>
    private bool _mapMoving;

    /// <summary>台湾 WaitingMsg / WaitingStr / MapMovingWait / WaitMsgTimer。</summary>
    /// WaitingMsg 在原文里是整条 MirMsg（ClMain.pas@4010 `WaitingMsg := msg`）——切图要用的
    /// x/y/darkness 都在 Param/Tag/Series 里，只存 body 字符串会把这三点丢掉，
    /// 于是地图换了、人却还站在旧坐标上。
    private int _waitingMapIdent;
    private string _waitingMapStr = "";
    private bool _mapMovingWait;
    private int _waitingMapX, _waitingMapY, _waitingMapDark;
    private long _waitMsgT0;                 // WaitMsgTimer.Enabled := TRUE 的时刻（ms）

    /// <summary>
    /// MapMoving 期间被暂缓（而不是丢弃）的下行消息，切图完成后按原序重放。
    ///
    /// 【为什么这里偏离台湾原文一处】台湾 @4008-4016 在 MapMoving 里是无条件 exit，
    /// 连服务端刚推来的「带名字 SM_TURN」也一起扔掉。服务端的第一次 SearchViewRange
    /// 紧跟在 RM_CHANGEMAP（@2282）之后 —— 实测客户端 14:30:49.398 收到 5 条带名字的
    /// Ident=10，全部在 MapMoving 窗口内被丢掉，之后只能等玩家逐格移动、服务端按
    /// check=2 分批补发，间隔 3~20 秒，且补发时对象已不是「新进入视野」，
    /// 部分不带名字（bodyLen=11，服务端 @12416 `if msg.Description &lt;&gt; ''` 才附名）。
    /// 症状就是你看到的「NPC 刷得慢 + 没名字」。
    /// 延后重放不改协议语义（仍是服务端真实发给本客户端的消息），只把「丢」改成「等」。
    /// </summary>
    private readonly List<MirMsg> _movingBuffer = new();

    /// <summary>SM_CLEAROBJECTS 到达时刻，用于「等不到 SM_CHANGEMAP」的兜底解除。</summary>
    private long _clearObjectsT0;

    /// <summary>台湾 pClientCheckSum1/2/3（SM_CHECK_CLIENTVALID 写入，供 CM_CLIENT_CHECKTIME 校验）。</summary>
    private int _clientCheckSum1, _clientCheckSum2, _clientCheckSum3;

    /// <summary>台湾 AreaStateValue（SM_AREASTATE）。</summary>
    private int _areaStateValue;

    /// <summary>台湾 MyHungryState（SM_MYSTATUS）。</summary>
    private int _myHungryState;

    /// <summary>台湾 AllowGroup（SM_LOGON 的 lTag1 低位 / SM_GROUPMODECHANGED / SM_CREATEGROUP_OK）。</summary>
    private bool _allowGroup;

    // DayBright / DarkLevel / ViewFog 用 UiGlobal 的单元级全局（UiControl.cs@44-48，
    // 逐字对应 ClMain.pas@455-456），这里不再重复声明。

    /// <summary>台湾 BoOneTimePassword（SM_NEXTTIME_PASSWORD）。</summary>
    private bool _boOneTimePassword;

    /// <summary>台湾 querymsgtime（行会/小地图/交易查询的节流时间戳）。</summary>
    private double _queryMsgTime;

    /// <summary>台湾 DealGold / DealRemoteGold / DealWho（交易）。</summary>
    private int _dealGold, _dealRemoteGold;
    private string _dealWho = "";

    /// <summary>台湾 FirstServerTime / FirstClientTime（SM_LOGON 重置，用于跑速校验）。</summary>
    private int _firstServerTime, _firstClientTime;

    // ================= 台湾 ClFunc 小工具（逐条对照）=================

    private static int Lobyte(int v) => v & 0xFF;
    private static int Hibyte(int v) => (v >> 8) & 0xFF;
    private static int Loword(int v) => v & 0xFFFF;
    private static int Hiword(int v) => (v >> 16) & 0xFFFF;
    private static int MakeLong(int lo, int hi) => (int)(((uint)lo & 0xFFFF) | (((uint)hi & 0xFFFF) << 16));

    /// <summary>
    /// 台湾 ClMain.pas@682-689 `GetRGB(c256: byte)` =
    /// `RGB(DxDraw1.DefColorTable[c256].rgbRed, rgbGreen, rgbBlue)`；
    /// 而 `@1300 DXDraw1.DefColorTable := WProgUse.MainPalette` —— 这张表就是 Prguse.wil 自带的
    /// 256 色调色板，**不是** 24 位颜色值。下行包的 param 高/低字节是调色索引，
    /// 所以必须按索引查表，直接当 $BBGGRR 解析会把任何颜色都算成红色系。
    /// 返回 0xRRGGBB。
    /// </summary>
    private int GetRGB(int c256)
    {
        if (_progUse != null) return _progUse.PaletteRgb(c256);
        // 素材未就绪时兜底：DelphiX DefColorTable 前 16 项（标准 VGA 16 色）
        int[] def16 =
        {
            0x000000, 0x800000, 0x008000, 0x808000, 0x000080, 0x800080, 0x008080, 0xC0C0C0,
            0x808080, 0xFF0000, 0x00FF00, 0xFFFF00, 0x0000FF, 0xFF00FF, 0x00FFFF, 0xFFFFFF
        };
        return def16[c256 & 0x0F];
    }

    /// <summary>DecodeBuffer(body, @rec, sizeof(rec)) 的等价：按 6bit 解出二进制记录。</summary>
    private static byte[] DecodeBuffer(string body, int size)
        => EdCode.Decode6BitBuf(body ?? "", size);

    // ================= Actor 列表操作（台湾 PlayScene.FindActor / NewActor / DelActor）=================

    private RemoteActor FindActor(int recog)
        => recog >= 0 && _actors.TryGetValue(recog, out var a) ? a : null;

    private RemoteActor NewActor(int recog, int x, int y, int dir, int feature, int status)
    {
        var a = new RemoteActor
        {
            Recog = recog,
            X = x,
            Y = y,
            Dir = dir & 0xFF,
            ChrLight = (dir >> 8) & 0xFF,
            Status = status,
            LastTick = Environment.TickCount,
        };
        a.SetFeature(feature);
        _actors[recog] = a;
        Log($"[Actor] new recog={recog} feature=0x{feature:X8} race={FeatureBits.Race(feature)} appr={(feature >> 16) & 0xFFFF}");
        return a;
    }

    private void DelActor(int recog)
    {
        if (recog >= 0) _actors.Remove(recog);
        // 台湾 PlayScn.pas@1885-1887 DeleteActor / @813-815 BoDelActor 删除处，三指针一起断：
        //   if TargetCret = TActor(ActorList[i]) then TargetCret := nil;
        //   if FocusCret = TActor(ActorList[i]) then FocusCret := nil;
        //   if MagicTarget = TActor(ActorList[i]) then MagicTarget := nil;
        // 台湾是**指针比较**，actor 从 ActorList 摘掉那一刻就断，不会留到 recog 被复用。
        // 本地存 recog，同一条语义必须在这里显式清，否则目标消失后新 actor 复用到同一号会被误提亮。
        if (_targetCret != null && _targetCret.Recog == recog) _targetCret = null;
        if (recog == _focusRecog) _focusRecog = 0;
        if (recog == _magicTargetRecog) _magicTargetRecog = 0;
    }

    /// <summary>台湾 @4125-4132 / @4193-4200 / @4594-4596 的「附名字串」段：
    /// body 前 11 字符是 TCharDesc，其后是 EncodeString("名字/颜色")。
    /// <para>
    /// **必须用 936(<see cref="EdCode.DecodeStringData"/>)，不能用 <c>DecodeString</c> 或 <c>DecodeStringAuto</c>。**
    /// </para>
    /// <para>
    /// 名字（NPC/怪物/玩家）全部来自服务端运行期数据 —— Envir 的 GBK 文本与 DBServer 的 GBK 存档，
    /// 不是编译进 exe 的繁体字面量，所以是 GBK 通道。
    /// </para>
    /// <para>
    /// 尤其不能用 Auto：它的「cp950 严格优先」在这里是**根本性失效**的判据 —— Big5 与 GBK 中文字节范围重叠，
    /// GBK 的中文字节几乎都能在 Big5 找到"合法"码位，严格模式不会抛异常，于是把 GBK 名字整串解码成错字。
    /// 实测 `b4abcbcdd4b1`（传/送/员）用 cp950 严格解得到"換冞埜"且不报错，用 936 才得到"传送员"。
    /// </para></summary>
    private static string TakeNameTail(string body)
    {
        if (body == null || body.Length <= RecordCodec.CHAR_DESC_ENC_LEN) return "";
        return EdCode.DecodeStringData(body.Substring(RecordCodec.CHAR_DESC_ENC_LEN));
    }

    /// <summary>把「名字/颜色」与「前缀\名字」拆到 actor：颜色 → NameColor，'\' 左 = DescUserName，右 = UserName。</summary>
    private void ApplyActorName(RemoteActor a, string data)
    {
        if (a == null || string.IsNullOrEmpty(data)) return;
        // 台湾 ClMain.pas@4140 `str := GetValidStr3 (data, data, ['/'])`：
        // dest 得第一段（名字），返回值是剩余（颜色数字）。本地 GetValidStr3 语义相同，
        // 因此必须「返回值 = 颜色、out = 名字/前缀\名字」，此前写反了 → ParseInt(名字)=0 → GetRGB(0) 判黑。
        string colorStr = MirSocket.GetValidStr3(data, out string namePart, '/');
        a.NameColor = GetRGB(ParseInt(colorStr, 0));
        a.DescUserName = MirSocket.GetValidStr3(namePart, out string name, '\\');
        a.UserName = name;
        Log($"[Name] recog={a.Recog} tail='{data}' colorStr='{colorStr}' rgb={a.NameColor:X6} desc='{a.DescUserName}' user='{a.UserName}'");
    }

    private static int ParseInt(string s, int def)
        => int.TryParse(s, out int v) ? v : def;

    // ================= 台湾 @4008-4021：case 之前的先行处理 =================

    /// <summary>
    /// 返回 true 表示「本消息已在 case 之外消化，不能再进 switch」。
    /// 原文 @4015 在 MapMoving 分支里无条件 exit：整屏对象没清完时，除 SM_CHANGEMAP 外全部丢弃。
    /// </summary>
    private bool HandleGamePrelude(MirMsg m)
    {
        if (_mapMoving)
        {
            if (m.Ident == MsgId.SM_CHANGEMAP)          // @4009-4014
            {
                _waitingMapIdent = m.Ident;             // @4010 WaitingMsg := msg
                _waitingMapStr = EdCode.DecodeStringData(m.Body ?? "");
                _waitingMapX = m.Head.Param;            // WaitingMsg.Param{x}
                _waitingMapY = m.Head.Tag;              // WaitingMsg.tag{y}
                _waitingMapDark = m.Head.Series;        // WaitingMsg.Series{darkness}
                _mapMovingWait = true;                  // @4012 MapMovingWait := TRUE
                _waitMsgT0 = Environment.TickCount64;   // @4013 WaitMsgTimer.Enabled := TRUE
                Log($"[Game] SM_CHANGEMAP 暂存切图请求 → {_waitingMapStr} ({_waitingMapX},{_waitingMapY}) dark={_waitingMapDark}");
            }
            else
            {
                // 原文在此 exit（丢弃）。本地改为延后：切图后按原序重放，
                // 否则服务端紧跟 RM_CHANGEMAP 推来的「带名字 SM_TURN」会整批丢掉。
                // 只缓存视野类消息，容量封顶，避免异常时无限增长。
                if (_movingBuffer.Count < 512) _movingBuffer.Add(m);
            }
            return true;                                // @4015 exit（含 SM_CHANGEMAP 本身）
        }

        if (m.Ident == MsgId.SM_DAYCHANGING)            // @4018-4021（只写两个指针，仍进 case）
        {
            // pDayBrightCheck^ / pDarkLevelCheck^ 指向的就是单元级 DayBright / DarkLevel
            UiGlobal.DayBright = m.Head.Param;
            UiGlobal.DarkLevel = m.Head.Tag;
            UiGlobal.ViewFog = UiGlobal.DarkLevel != 0;
        }

        return false;
    }

    /// <summary>
    /// 台湾 ClMain.pas@2693-2730 WaitMsgTimerTimer。
    ///
    /// 【曾经的致命缺陷】本方法早就写好了，但从没有人调用它：SM_CLEAROBJECTS 把 MapMoving 置 TRUE，
    /// SM_CHANGEMAP 只是被暂存进 _waitingMapStr，然后切图永远不执行；而 MapMoving 一直为 TRUE，
    /// HandleGamePrelude 会把此后每一条下行消息（SM_WALK / SM_TURN / SM_SYSMESSAGE / SM_ITEMSHOW…）
    /// 统统丢弃 —— 实机表现就是「换不了图，人也彻底不动」。
    /// 现已挂到 Update 每帧调用。
    /// </summary>
    private void PumpWaitingMap()
    {
        // 兜底：收到 SM_CLEAROBJECTS 却始终等不到 SM_CHANGEMAP（服务端异常路径）时，
        // 不能让 MapMoving 永久卡住（台湾原文会一直 exit，本地不再复刻这个死状）。
        if (_mapMoving && !_mapMovingWait && Environment.TickCount64 - _clearObjectsT0 > 3000)
        {
            _mapMoving = false;
            Log("[Game] MapMoving 超时 3s 未收到 SM_CHANGEMAP → 强制解除并重放暂缓消息");
            ReplayMovingBuffer();
            return;
        }
        if (!_mapMovingWait) return;
        if (_player == null)                                // @2695 if Myself = nil then exit
        {
            _mapMovingWait = false;
            _mapMoving = false;
            return;
        }

        // WaitMsgTimer 在 ClMain.dfm 里没有显式 Interval ⇒ Delphi TTimer 默认 1000ms。
        // 每个间隔检查一次 Myself.ActionFinished；动作没做完就跳过，等下一个间隔（@2696）。
        // 台湾 WaitMsgTimer 在 ClMain.dfm 里没有显式 Interval ⇒ TTimer 默认 1000ms。
        // 这个等待的作用不只是「等动作」——服务端在 RM_CHANGEMAP 之后才陆续推 NPC/怪物，
        // 等满 1 秒时第一批对象已经进了暂缓队列，切图瞬间画面上就有 NPC，所以台湾「不觉得慢」。
        // 本地曾降到 50ms：地图秒出，但服务端数据还没到，出现「空地站一会儿 NPC 才冒出来」。
        // 折中到 300ms：覆盖绝大多数服务端首包往返，同时把可感知停顿压到 0.3 秒。
        if (Environment.TickCount64 - _waitMsgT0 < 300) return;
        if (!_player.CanNextAction) return;                 // @2696 Myself.ActionFinished

        _mapMovingWait = false;                             // @2701
        _mapMoving = false;                                 // @2702

        if (_waitingMapIdent != MsgId.SM_CHANGEMAP || string.IsNullOrEmpty(_waitingMapStr))
        {
            _waitingMapIdent = 0;
            _waitingMapStr = "";
            return;
        }

        // @2704-2707 if MDlgX <> -1 then begin FrmDlg.CloseMDlg; MDlgX := -1; end
        //   真关 NPC 对话窗（DMerchantDlg / DMenuDlg / DSellDlg）：此前只调了 ClearHint，
        //   对话框留在屏幕上 —— 一是传完图对话框不消失，二是它 Floating 在 (0,0) 盖住
        //   顶部那排按钮（小地图/组队…），鼠标移过去命中的是对话窗，按钮 tooltip 就出不来。
        //   CloseMDlg 幂等，未打开时无副作用，所以不必像原文那样靠 MDlgX<>-1 判断。
        _ui?.CloseMDlg();
        //   物品悬停提示也收掉（否则提示会跨图残留，下一帧会按新指针位置重建）
        ClearHint();
        // @2708 ClearDropItems —— 台湾只清地面表 DropedItemList，暂存表 DropItems 不动
        _groundItems.Clear();
        _focusItem = null;
        // @2709 PlayScene.CleanObjects
        _actors.Clear();
        // CleanObjects@401-404 还清 GroundEffectList + EffectList：切图后上一张图的魔法特效 /
        // 挖矿碎石不能跟到新场景（本地原先只清 actor，特效表一直留着）。
        _magicEffs.Clear();
        _mapEffs.Clear();
        // @2710 MapTitle := ''
        _mapTitle = "";
        // @2711-2716 PlayScene.SendMsg(SM_CHANGEMAP, 0, x, y, darkness, 0, 0, 0, mapname)
        SwitchMap(_waitingMapStr, _waitingMapX, _waitingMapY, _waitingMapDark);
        // @2717 Myself.CleanCharMapSetting(x, y) —— 已在 SwitchMap 里立即落位
        // @2725-2727 TargetX := -1; TargetCret := nil; FocusCret := nil
        _player.TargetX = -1;
        _player.TargetY = -1;

        Log($"[Game] WaitMsgTimer 到点 → 执行切图 {_waitingMapStr} ({_waitingMapX},{_waitingMapY}) dark={_waitingMapDark}");
        _waitingMapIdent = 0;
        _waitingMapStr = "";

        // 新图已加载、人已落位、MapMoving 已解除 → 把切图前暂缓的消息按原序兑现
        ReplayMovingBuffer();
    }

    /// <summary>
    /// 重放 MapMoving 期间延后的消息（服务端在 RM_CHANGEMAP 之后立刻推来的那批，
    /// 其中「带名字 SM_TURN」就是 NPC 立刻有名字的唯一来源）。
    /// SM_CLEAROBJECTS / SM_CHANGEMAP 必须剔除：前者会把 MapMoving 重新拉回 TRUE，后者已处理。
    /// </summary>
    private void ReplayMovingBuffer()
    {
        if (_movingBuffer.Count == 0) return;
        int total = _movingBuffer.Count;
        var replay = new List<MirMsg>(_movingBuffer);
        _movingBuffer.Clear();
        int done = 0;
        foreach (var mm in replay)
        {
            if (mm.Ident == MsgId.SM_CLEAROBJECTS || mm.Ident == MsgId.SM_CHANGEMAP) continue;
            if (!HandleGamePrelude(mm)) HandleGameMessage(mm);
            done++;
        }
        Log($"[Game] 延后消息重放 {done}/{total} 条（切图前被暂缓的视野/状态消息）");
    }

    // ================= 地图切换（台湾 @4024-4034 SM_NEWMAP / @2711-2716 SM_CHANGEMAP）=================

    private void SwitchMap(string mapName, int x, int y, int darkness)
    {
        // @4026 MapTitle := ''
        _mapTitle = "";
        Log($"[Game] SM_NEWMAP → {mapName} ({x},{y}) dark={darkness}");
        try
        {
            LoadMap(mapName);
        }
        catch (Exception ex)
        {
            // 没有这张图就如实报错上屏，绝不让玩家停在一张不存在的地图上
            AddSysMsg($"地图 {mapName} 加载失败。");
            Log("[Game] LoadMap 异常：" + ex);
            return;
        }

        // 切图后视野内的旧对象全部作废（台湾 PlayScene.CleanObjects，@401-404 含两张特效表）
        _actors.Clear();
        _magicEffs.Clear();
        _mapEffs.Clear();

        // @4028-4033 PlayScene.SendMsg(SM_NEWMAP, 0, Param{x}, Tag{y}, Series{darkness}, ...)
        //   落点必须「立即」：切图不是走一步，走 PlaceSelf 的 StepFrom 分支会把
        //   (x,y) 与新坐标并成一步走路的插值动画，人看起来还在原地。
        PlaceSelfNow(x, y);
        ApplyDarkness(darkness);
        RefreshMapInfo();
    }

    /// <summary>
    /// 台湾 TActor.CleanCharMapSetting（Actor.pas@2352-2363）：XX/YY/RX/RY := x,y;
    /// oldx/oldy := x,y; CurrentAction := 0; currentframe := -1; CleanUserMsgs。
    /// 即「直接落位 + 动作复位到站立」，不经过任何走路插值。
    /// </summary>
    private void PlaceSelfNow(int x, int y)
    {
        if (_player == null) return;
        _player.GridX = x;
        _player.GridY = y;
        _player.TargetX = -1;
        _player.TargetY = -1;
        _player.Action = HumPlayer.ActionKind.Stand;   // CurrentAction := 0
        _player.AnimFrame = 0;               // currentframe := -1（本地 0 基）
        _player.CancelMove();
        if (_map != null)
        {
            // 与每帧相机公式（Game1.cs「相机吃浮点 GridX」那两行）必须完全一致，都是「格中心对齐锚点」。
            // 原先这里少了 UnitX/2、UnitY/2，导致每次落地相机会横跳 24px、纵跳 16px，下一帧又被拉回。
            _camX = x * MapFile.UnitX + MapFile.UnitX / 2f - AnchorX;
            _camY = y * MapFile.UnitY + MapFile.UnitY / 2f - AnchorY;
        }
    }

    /// <summary>台湾 SM_NEWMAP 的 Series = darkness（0..5），驱动亮度/雾。</summary>
    private void ApplyDarkness(int darkness)
    {
        UiGlobal.DayBright = darkness;
        UiGlobal.DarkLevel = darkness;
        UiGlobal.ViewFog = darkness > 0;
        RefreshMapInfo();
    }

    private string _mapTitle = "";

    /// <summary>
    /// 台湾 PlayScn.pas@2009-2013 的动作公共段：凡是 SM_TURN/SM_RUN/SM_WALK/SM_BACKSTEP/
    /// SM_DEATH/SM_SKELETON/SM_DIGUP/SM_ALIVE 到达，都执行 `actor.ChrLight := Hibyte(cdir)`。
    /// 台湾 Myself 就是 ActorList 里的那个 actor；本地 _player(HumPlayer) 与 _actors 是两套对象，
    /// 所以必须把 cdir 高字节显式带到 _player.ChrLight（否则佩戴蜡烛/火把永远点亮不了自己）。
    /// </summary>
    private void PlaceSelf(int x, int y, int dir, int chrLight = -1)
    {
        if (_player == null) return;
        if (chrLight >= 0) _player.ChrLight = chrLight;
        int ox = (int)MathF.Round(_player.GridX);
        int oy = (int)MathF.Round(_player.GridY);
        int d = Math.Max(Math.Abs(x - ox), Math.Abs(y - oy));
        // SM_WALK 相邻 1 格 / SM_RUN 相邻 2 格 → 播一步动画；其余（NEWMAP 落点等）直接定位
        if (d >= 1 && d <= 2 && _player.CanNextAction)
            _player.StepFrom(ox, oy, x, y, dir & 0xFF, d >= 2);
        else
        {
            _player.GridX = x;
            _player.GridY = y;
            _player.Dir = dir & 0xFF;
        }
        _player.CancelMove();
        // 台湾相机不在这里跳：PlayScn.pas@919-925 每帧按 Myself.ShiftX/ShiftY 连续滚动，
        // 相机位置只在渲染期由「人物浮点位置」算出。本地对应 Game1.cs 里每帧
        // `_camX = _player.GridX * UnitX + UnitX/2f - AnchorX` 那两行。
        // 原先这里也设一次相机（且少了半格），StepFrom 插值时人物还没到终点、相机却先跳到终点，
        // 观感就是「迈步瞬间人被后退一格」，并且每落地一次抖 24px/16px。故此处不再设。
    }

    // ================= 台湾 @4023-5311：case msg.Ident of 的 150 个分支 =================

    /// <summary>返回 true = 已按台湾原文处理；false = 不在这 150 个分支里（由调用方按 else 分支上屏）。</summary>
    private bool HandleGameMessage(MirMsg m)
    {
        int recog = m.Head.Recog;
        int param = m.Head.Param;
        int tag = m.Head.Tag;
        int series = m.Head.Series;
        string body = m.Body ?? "";
        RemoteActor actor;

        switch (m.Ident)
        {
            // ---------- @4024 SM_NEWMAP ----------
            case MsgId.SM_NEWMAP:
                SwitchMap(EdCode.DecodeStringData(body), param, tag, series);
                return true;

            // ---------- @4036 SM_LOGON ----------
            case MsgId.SM_LOGON:
                {
                    _firstServerTime = 0;
                    _firstClientTime = 0;
                    // 台湾 @5430-5435 ClientGetStartPlay（cnsPlay 分支）：
                    //   ClearBag; DScreen.ClearChatBoard; ... —— 小退重进会再走一遍。
                    // 注意：**不要在这里「重置」已有的 PlayerStats**（再赋一份空对象、或清 UseItems）。
                    // 实测服务端 SM_ABILITY 可能先于 SM_LOGON 到达，一重置就把刚填好的等级/属性抹掉，
                    // 第一个角色也中招。台湾的 Myself 是在 @4042 PlayScene.SendMsg(SM_LOGON,…) 里**新建**的
                    // （ResetGameVariables@2871 已经把它置 nil），对应下面那句 `if (_me == null) new`：
                    // 只在对象确实不存在时建，绝不会覆盖已经到手的数据。
                    _ui?.ClearBag();
                    ClearChatBoardLocal();
                    byte[] wl = DecodeBuffer(body, RecordCodec.BODY_WL_SIZE);
                    RecordCodec.DecodeBodyWL(wl, out int lParam1, out int lParam2, out int lTag1, out _);

                    // @4042-4049 PlayScene.SendMsg(SM_LOGON, Recog, Param{x}, Tag{y}, Series{dir}, lParam1{Feature}, lParam2{Status}, '')
                    _myRecog = recog;
                    // 台湾 PlayScn.pas@1979：SM_LOGON 到达时 Myself 在这里才重建
                    // （ClMain.pas@2871 ResetGameVariables 已把它置 nil）。_player 若只靠启动时那一次，
                    // 小退重进就仍带着上一局的 _dead；这里与 EnsureMe 同构，只在对象不存在时新建。
                    EnsurePlayer();
                    // 台湾 @4042 PlayScene.SendMsg(SM_LOGON,…) → PlayScn.pas@1979：Myself 在这里才重建
                    // （ResetGameVariables@2871 已把 Myself 置 nil）。本地对应「_me 为空时才新建」：
                    // Name/UserName/GuildName/Sex/Hair 全部回到空白，随后由 SM_USERNAME
                    // 和本段的 ApplySelfFeature(lParam1) 填真值 —— 与台湾完全同序。
                    EnsureMe();     // 台湾 @4042 PlayScene.SendMsg 在这里重建 Myself；同时把新对象同步给 UI 面板
                    // 台湾 PlayScn.pas@1979 SM_LOGON：actor.ChrLight := Hibyte(cdir)（进游戏就把灯带上）
                    PlaceSelf(param, tag, series & 0xFF, Hibyte(series));
                    if (_player != null)
                    {
                        ApplySelfFeature(lParam1);
                        _player.ApplyState(lParam2);   // 台湾 @4042-4049 的 state → Actor.pas@1079 State
                        if (param >= 0) { _player.GridX = param; }
                        if (tag >= 0) { _player.GridY = tag; }
                    }

                    // @4050 DScreen.ChangeScene(stPlayGame)：本地 _inGame=true 后 Game1 就停画登录链
                    // （登录层的 Update/Draw 都在 !_inGame 时才跑），无需再通知 LoginScene
                    _inGame = true;
                    // 台湾 ClMain.pas@963 在 ResetVars 里 `BoPlaySoundEffect := TRUE`：
                    // 每次进游戏音效开关归位成「开」。本地 UiPanel 只建一次，不重置会带着上一次的值。
                    if (_ui != null) _ui.SoundOn = true;
                    if (_snd != null) _snd.Enabled = true;
                    // 台湾 PlayScn.pas@290-294 SoundOnTimer 里才有 PlaySound(s_main_theme)，而
                    // @275 MainSoundTimer.Enabled := FALSE、@358-359 的启用两行是注释掉的 →
                    // 台湾游戏内根本不播 s_main_theme。这里保持静默，不再补播。

                    // 场景切换到游戏：登录树的按钮若还攥着 MouseCaptureControl，游戏树递归不到它，
                    // MouseUp 永远不会释放 → 之后**全屏任意点击**都被它吞掉（人物不能走动）。
                    // 台湾 ClearAll/ChangeScene 时控件随窗口销毁、捕获随之作废，这里补等价语义。
                    if (UiGlobal.MouseCaptureControl != null)
                    {
                        Log($"[UI] 切场景释放遗留捕获 {UiGlobal.MouseCaptureControl.GetType().Name}");
                        UiGlobal.ReleaseDCapture();
                    }
                    UiGlobal.ReleaseDFocus();

                    // @4051 SendClientMessage(CM_QUERYBAGITEMS, 0, 0, 0, 0)
                    _net?.SendClientMessage(MsgId.CM_QUERYBAGITEMS, 0, 0, 0, 0);

                    // @4052-4053 if Lobyte(Loword(wl.lTag1)) = 1 then AllowGroup := TRUE
                    _allowGroup = (Lobyte(Loword(lTag1)) == 1);

                    // @4054 BoServerChanging := FALSE
                    if (_net != null) _net.BoServerChanging = false;

                    Log($"[Game] SM_LOGON recog={recog} pos={param},{tag} dir={(series & 0xFF)} feature={lParam1} status={lParam2} AllowGroup={_allowGroup}");
                    return true;
                }

            // ---------- @4067 SM_CHECK_CLIENTVALID ----------
            case MsgId.SM_CHECK_CLIENTVALID:
                {
                    byte[] smsg = DecodeBuffer(body, 4);      // TShortMessage = Ident + Msg 两个 word
                    _clientCheckSum1 = recog;
                    _clientCheckSum2 = MakeLong(param, tag);
                    _clientCheckSum3 = smsg.Length >= 4
                        ? MakeLong(RecordCodec.U16(smsg, 0), RecordCodec.U16(smsg, 2))
                        : 0;
                    Log($"[Game] SM_CHECK_CLIENTVALID checksum={_clientCheckSum1:X}/{_clientCheckSum2:X}/{_clientCheckSum3:X}");
                    return true;
                }

            // ---------- @4077 SM_RECONNECT ----------
            case MsgId.SM_RECONNECT:
                // @4079 ClientGetReconnect(body)：台湾用新地址重建连接（body = "addr/port"）。
                {
                    string str = EdCode.DecodeString(body);
                    string rest = MirSocket.GetValidStr3(str, out string addr, '/');
                    int port = ParseInt(rest, 0);
                    Log($"[Game] SM_RECONNECT → {addr}:{port}");
                    if (!string.IsNullOrEmpty(addr) && port > 0)
                        _net?.SwitchToPlay(addr, port);
                    else
                        AddSysMsg("服务器要求重新连接，但地址无效。");
                    return true;
                }

            // ---------- @4082 SM_TIMECHECK_MSG ----------
            case MsgId.SM_TIMECHECK_MSG:
                // @4084 CheckSpeedHack(msg.Recog)：客户端拿服务器时间戳校正本地计时，不产生可见反馈
                _firstServerTime = recog;
                _firstClientTime = Environment.TickCount;
                return true;

            // ---------- @4087 SM_AREASTATE ----------
            case MsgId.SM_AREASTATE:
                _areaStateValue = recog;
                Log($"[Game] SM_AREASTATE = {recog}");
                return true;

            // ---------- @4092 SM_MAPDESCRIPTION ----------
            case MsgId.SM_MAPDESCRIPTION:
                // @4094 ClientGetMapDescription(body)：地图说明来自地图文件（本机 GBK），按 GBK 解
                // 台湾 ClMain.pas@5491-5498：
                //   body := DecodeString(body);
                //   body := GetValidStr3(body, data, [#13]);
                //   MapTitle := data;      ← 底部左下角那行的「地图名」就是这里的第一段
                _mapDescription = EdCode.DecodeStringData(body);
                _mapTitle = _mapDescription;
                int firstCr = _mapTitle.IndexOf('\r');
                if (firstCr >= 0) _mapTitle = _mapTitle.Substring(0, firstCr);
                int firstNl = _mapTitle.IndexOf('\n');
                if (firstNl >= 0) _mapTitle = _mapTitle.Substring(0, firstNl);
                Log($"[Game] SM_MAPDESCRIPTION = {_mapDescription}");
                return true;

            // ---------- @4097 SM_ADJUST_BONUS ----------
            case MsgId.SM_ADJUST_BONUS:
                _ui?.ClientGetAdjustBonus(recog, body);
                return true;

            // ---------- @4102 SM_MYSTATUS ----------
            case MsgId.SM_MYSTATUS:
                _myHungryState = param;                   // @4104 MyHungryState := msg.Param
                return true;

            // ---------- @4107 SM_TURN ----------
            case MsgId.SM_TURN:
                {
                    string data = TakeNameTail(body);
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    actor = FindActor(recog);
                    if (actor == null) actor = NewActor(recog, param, tag, series, feature, status);
                    else if (desc.Length >= RecordCodec.CHAR_DESC_SIZE) actor.SetFeature(feature);   // 台湾 @2009 只在 nil 时建 actor（NewActor 内部才设 Feature）。
                                                      // 但 SM_HIT(@607) 与 SM_GROUPPOS(@677) 会以 feature=0 先建出 actor，
                                                      // 之后这条 SM_TURN 因 actor 非 nil 就不再写 Feature → 该角色永久停在
                                                      // race=0/dress=0，商人被当人形画成裸身。每次带 cdesc 的消息都同步一次即可自愈。
                    actor.ChrLight = Hibyte(series);   // PlayScn@2012 公共段：ChrLight 立即落地，不进队列
                    // 台湾 Actor.pas@1082（ReadyAction，SM_TURN/WALK/BACKSTEP/RUSH/RUSHKUNG/RUN/DIGUP/ALIVE 公共段）：
                    //   if State and STATE_OPENHEATH <> 0 then BoOpenHealth := TRUE
                    // STATE_OPENHEATH = $00000002（Grobal2.pas@780），服务端 MakeOpenHealth（心灵启示，Magic.pas@964）
                    // 把它并进 CharStatusEx 下发；效果期间每次动作同步都会把头顶血条重新点亮。
                    if ((status & 0x00000002) != 0) actor.BoOpenHealth = true;
                    if (recog != _myRecog)
                    {
                        // ReadyAction@1078-1186：Dir 与 CurrentAction 都在队列里落地。
                        // ClMain@4117 也是 PlayScene.SendMsg(SM_TURN, ...)；
                        // CalcActorFrame@2537-2545 复用 ActStand 帧段并 Shift(Dir, 0, 0, endframe-startframe+1)。
                        int tDir = series & 0xFF, tStat = status;
                        actor.SendMsg(MsgId.SM_TURN, a2 =>
                        {
                            a2.Dir = tDir;
                            a2.Status = tStat;      // ReadyAction@1078-1079：Feature/State 同时落地
                            a2.Action = 13;
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                        });
                    }
                    else actor.Dir = series & 0xFF;
                    if (recog == _myRecog)
                    {
                        ApplySelfDesc(feature, status, param, tag, series & 0xFF);
                        // 台湾 PlayScn.pas@2012：动作公共段一律 actor.ChrLight := Hibyte(cdir)。
                        // 本地自己不在 _actors 里，必须单独落到 HumPlayer 上。
                        if (_player != null) _player.ChrLight = Hibyte(series);
                    }
                    if (!string.IsNullOrEmpty(data)) ApplyActorName(actor, data);
                    return true;
                }

            // ---------- @4135 SM_BACKSTEP ----------
            case MsgId.SM_BACKSTEP:
                {
                    string data = TakeNameTail(body);
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    if (recog != _myRecog)
                    {
                        actor = FindActor(recog);
                        if (actor == null) actor = NewActor(recog, param, tag, series, feature, status);
                        else if (desc.Length >= RecordCodec.CHAR_DESC_SIZE) actor.SetFeature(feature);            // 见 SM_TURN 处注释：已存在的 actor 也要同步最新 cdesc
                        // 台湾 ReadyAction@1178-1182：XX/YY/Dir 是在消息被取出的那一刻才落地
                        int bpx = param, bpy = tag, bdir = series & 0xFF, plight = Hibyte(series);
                        // 台湾 Actor.pas@2546-2561 把 SM_WALK 和 SM_BACKSTEP 写在**同一个分支**里：
                        // 帧段都是 HA.ActWalk（start 64 / 6 帧 / skip 2），唯一区别是
                        // `Shift(GetBack(Dir), movestep, 0, ...)` 用反方向算位移。
                        // 本地原来在这里只 `actor.Action = 0`（当成站立），所以后退完全没有走路动作。
                        // 台湾 ClMain.pas@4145-4152 `PlayScene.SendMsg(SM_BACKSTEP, ...)`：同样走消息队列
                        actor.SendMsg(MsgId.SM_BACKSTEP, a2 =>
                        {
                            a2.X = bpx;
                            a2.Y = bpy;
                            a2.Dir = bdir;
                            a2.ChrLight = plight;
                            a2.Action = 1;
                            a2.BackStep = true;
                            a2.NormMove = false;                  // @2189 fastmove 分支，不是 normmove
                            a2.RushKung = false;
                            a2.RushDir = 0;
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                            a2.LastTick = Environment.TickCount;
                        });
                        if (!string.IsNullOrEmpty(data)) ApplyActorName(actor, data);
                    }
                    if (recog == _myRecog)
                    {
                        ApplySelfDesc(feature, status, param, tag, series & 0xFF);
                        PlaceSelf(param, tag, series & 0xFF, Hibyte(series));
                        // 后退同样是 ActWalk（@2546-2561），但台湾 Actor.pas@2308-2311 在它播完后
                        // 置 DizzyDelayTime := 1000（1 秒掉饭捞），所以这里先打标记，由 HumPlayer 播完兑现。
                        if (_player != null)
                        {
                            _player.BoBackStep = true;
                            _player.PlayOnce(HumPlayer.ActionKind.Walk);
                        }
                        _actionLock = false;
                    }
                    return true;
                }

            // ---------- @4163 SM_SPACEMOVE_HIDE / SM_SPACEMOVE_HIDE2 ----------
            case MsgId.SM_SPACEMOVE_HIDE:
            case MsgId.SM_SPACEMOVE_HIDE2:
                _snd?.Play(SoundSystem.s_spacemove_out);   // @1237 / @1243 ReadyAction 瞬移离场音
                if (recog != _myRecog) DelActor(recog);    // @4166-4168
                return true;

            // ---------- @4171 SM_SPACEMOVE_SHOW / SM_SPACEMOVE_SHOW2 ----------
            case MsgId.SM_SPACEMOVE_SHOW:
            case MsgId.SM_SPACEMOVE_SHOW2:
                {
                    _snd?.Play(SoundSystem.s_spacemove_in);    // @1251 / @1259 ReadyAction 瞬移进场音
                    string data = TakeNameTail(body);
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    if (recog != _myRecog)                 // @4182-4184 PlayScene.NewActor
                    {
                        // 台湾 NewActor（PlayScn.pas@1718-1722）在 recog 已存在时直接 return 已有对象，
                        // 不会重建 —— 本地若照字面「无条件 NewActor」会把同名 actor 的 UserName/HP/血条整体清空，
                        // 表现为该角色名字消失、外观被 feature 之外的状态重置。这里按台湾语义改成「有则同步、无则新建」。
                        actor = FindActor(recog);
                        if (actor == null) actor = NewActor(recog, param, tag, series, feature, status);
                        else if (desc.Length >= RecordCodec.CHAR_DESC_SIZE) actor.SetFeature(feature);
                    }
                    actor = FindActor(recog);
                    if (actor == null) actor = NewActor(recog, param, tag, series, feature, status);
                    actor.Dir = series & 0xFF;
                    actor.ChrLight = Hibyte(series);
                    if (!string.IsNullOrEmpty(data)) ApplyActorName(actor, data);
                    else _net?.SendClientMessage(MsgId.CM_QUERYUSERNAME, recog,
                                                      (ushort)(param & 0xFFFF), (ushort)(tag & 0xFFFF), 0);
                    return true;
                }

            // ---------- @4203 SM_WALK / SM_RUSH / SM_RUSHKUNG ----------
            case MsgId.SM_WALK:
            case MsgId.SM_RUSH:
            case MsgId.SM_RUSHKUNG:
                {
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    // @4208 if (Recog <> Myself.RecogId) or (Ident = SM_RUSH) or (Ident = SM_RUSHKUNG)
                    // @4208 台湾写的条件是 (Recog <> Myself.RecogId) or (Ident = SM_RUSH) or (Ident = SM_RUSHKUNG)，
                    // 但 PlayScn.pas@1718-1722 的 NewActor 先 FindActor、recog = Myself.RecogId 时直接返回 Myself，
                    // 所以自己绝不会被建成一个新的 RemoteActor。本地 FindActor 不含自己，照字面走会给自己建出一个
                    // 静止的分身（野蛮冲撞时尤其明显：场上多一个不动的主角、动作帧也不再是 ActRushLeft/Right）。
                    if (recog != _myRecog)
                    {
                        actor = FindActor(recog);
                        // 台湾 ClMain.pas@4209 三条都走 PlayScene.SendMsg，而 PlayScn.pas@2004-2020
                        // 的「建 actor 白名单」只含 SM_WALK（SM_RUSH / SM_RUSHKUNG 不在其中）——
                        // 所以只有 SM_WALK 允许在 actor 缺失时 NewActor，另外两条直接 exit。
                        if (actor == null)
                        {
                            if (m.Ident == MsgId.SM_WALK)
                                actor = NewActor(recog, param, tag, series, feature, status);
                            else
                                return true;
                        }
                        if (desc.Length >= RecordCodec.CHAR_DESC_SIZE) actor.SetFeature(feature);
                        // 台湾 ReadyAction@1178-1182：XX/YY/Dir 在消息被取出的那一刻才落地
                        int wpx = param, wpy = tag, wdir = series & 0xFF, wlight = Hibyte(series);
                        // 台湾 ClMain.pas@4209-4216 把这条动作整个塞进消息，由 ReadyAction@1178-1182
                        // （XX/YY/Dir）与 @1185-1186（CurrentAction := msg.Ident + CalcActorFrame）在
                        // 真正轮到它时才落地；ProcMsg@1211 当前动作没播完就留在 MsgList。
                        int pident = m.Ident;
                        // 诊断（可删）：神兽跟随瞬移定性用。要分清两种可能：
                        //   A 服务端每条就跨 2 格 -> 客户端任何插值都补不回来（Shift 的 movestep 上限是 1 格）
                        //   B 服务端每条约 1 格，但本地在上一条还没播完时到达 -> SendMsg 会删掉队列里那条旧的，
                        //     中间一格被 whole 丢掉 -> 本地看起来一次跨 2 格
                        // 打「到达时」的坐标 + 队列长度 + 上一条是否还在播，和 [Mun] land（动作真正开始那一刻）对照即可。
                        int mrace54 = actor.Feature & 0xFF;
                        if (mrace54 == 54 || mrace54 == 19)
                            Diag($"[Mov0] recog={actor.Recog} id={pident} arrive={wpx},{wpy} "
                                + $"curpos={actor.X},{actor.Y} q={actor.MsgList.Count} "
                                + $"act={actor.Action} el={Environment.TickCount - actor.ActTick}");
                        actor.SendMsg(pident, a2 =>
                        {
                            a2.X = wpx;
                            a2.Y = wpy;
                            a2.Dir = wdir;
                            a2.ChrLight = wlight;
                            a2.BackStep = false;
                            // 台湾 Move@2191-2192：SM_RUSH / SM_RUSHKUNG 是 normmove，@2245 不参与 msgmuch 加速
                            a2.NormMove = (pident == MsgId.SM_RUSH || pident == MsgId.SM_RUSHKUNG);
                            a2.RushKung = (pident == MsgId.SM_RUSHKUNG);
                            if (pident == MsgId.SM_RUSH)
                            {
                                // 台湾 Actor.pas@2562-2585：RushDir 在 0/1 之间翻转，决定用
                                // ActRushLeft(start 128) 还是 ActRushRight(start 131)，两套都是 frame 3 / skip 5 / ftime 120。
                                if (a2.RushDir == 0) { a2.RushDir = 1; a2.Action = 10; }
                                else { a2.RushDir = 0; a2.Action = 11; }
                            }
                            else if (pident == MsgId.SM_RUSHKUNG)
                                a2.Action = 2;                  // 台湾 @2586-2596 用 HA.ActRun（6 帧 / skip 2）
                            else
                                a2.Action = 1;                  // SM_WALK → HA.ActWalk（6 帧 / skip 2）
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                            a2.LastTick = Environment.TickCount;
                            int ra2 = a2.Feature & 0xFF;
                            if (ra2 == 54 || ra2 == 55)
                                Diag($"[Mun] land recog={a2.Recog} id={pident} -> {a2.X},{a2.Y} q={a2.MsgList.Count}");
                        });
                    }
                    if (recog == _myRecog)
                    {
                        float ox = _player != null ? _player.GridX : param;
                        float oy = _player != null ? _player.GridY : tag;
                        PlaceSelf(param, tag, series & 0xFF, Hibyte(series));
                        // 自己被冲撞：台湾 ReadyAction@1185 `CurrentAction := msg.Ident` + CalcActorFrame，
                        // 直接接管当前动作（不等手上的动作播完），所以这里也是强制接管而不是 PlayOnce。
                        // 位移：台湾 Move()@2250-2252 在动作帧里逐帧 Shift 滑过去（3 帧滑 1 格），
                        // 所以把起点格一起传进去做帧内插值，否则就是「先瞬移再播冲撞帧」。
                        if (m.Ident == MsgId.SM_RUSH)
                        {
                            _selfRushLeft = !_selfRushLeft;
                            _player?.PlayRush(_selfRushLeft, ox, oy, param, tag);
                        }
                        else if (m.Ident == MsgId.SM_RUSHKUNG)
                            _player?.PlayRushKung(ox, oy, param, tag);
                        _actionLock = false;    // 服务端确认了我这一步 → 与 +GOOD 同效，放行下一步
                    }
                    // @4217-4218：`if msg.Ident = SM_RUSH then LatestRushRushTime := GetTickCount`
                    // 原文不分自己/别人，凡是收到 SM_RUSH 就刷新，UseMagic@2075 的 3 秒锁全靠这一句。
                    // 本地原来只读不写 → 27 号野蛮冲撞的 3 秒冷却恒失效（差值永远是极大值），可以连发。
                    if (m.Ident == MsgId.SM_RUSH) _latestRushRushTime = _totalMs;
                    return true;
                }

            // ---------- @4221 SM_RUN ----------
            case MsgId.SM_RUN:
                {
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    if (recog != _myRecog)                     // @4225
                    {
                        actor = FindActor(recog);
                        if (actor == null) actor = NewActor(recog, param, tag, series, feature, status);
                        else if (desc.Length >= RecordCodec.CHAR_DESC_SIZE) actor.SetFeature(feature);        // 同上：已存在的 actor 也要同步最新 cdesc
                        // 台湾 ReadyAction@1178-1182：XX/YY/Dir 在消息被取出时才落地
                        int rpx = param, rpy = tag, rdir = series & 0xFF, rlight = Hibyte(series);
                        // 台湾 ClMain.pas@4226-4233：整条动作塞进消息，由 ProcMsg@1211 按序播（ReadyAction@1185）
                        actor.SendMsg(MsgId.SM_RUN, a2 =>
                        {
                            a2.X = rpx;
                            a2.Y = rpy;
                            a2.Dir = rdir;
                            a2.ChrLight = rlight;
                            a2.NormMove = false;   // @2191：SM_RUN 不是 normmove，仍参与 msgmuch 加速
                            a2.RushKung = false;
                            a2.Action = 2;
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                            a2.LastTick = Environment.TickCount;
                        });
                    }
                    else
                    {
                        PlaceSelf(param, tag, series & 0xFF, Hibyte(series));
                        _actionLock = false;    // 服务端确认奔跑这一步 → 放行下一步
                    }
                    return true;
                }

            // ---------- @4236 SM_CHANGELIGHT ----------
            case MsgId.SM_CHANGELIGHT:
                // 台湾 ClMain.pas@4238-4241：actor := PlayScene.FindActor(msg.Recog);
                //   if actor <> nil then actor.ChrLight := msg.Param
                // 台湾 FindActor 对自己返回 Myself（同一个对象），本地自己不在 _actors 里，
                // 所以 recog = _myRecog 时必须落到 _player，否则装蜡烛/火把后玩家光源恒为 0。
                if (recog == _myRecog)
                {
                    if (_player != null) _player.ChrLight = param;
                    Log($"[Light] SM_CHANGELIGHT(自己) ChrLight={param}");
                    return true;
                }
                actor = FindActor(recog);
                if (actor != null) actor.ChrLight = param;   // @4240
                return true;

            // ---------- @4244 SM_LAMPCHANGEDURA ----------
            case MsgId.SM_LAMPCHANGEDURA:
                // @4246-4248 if UseItems[U_RIGHTHAND].S.Name <> '' then UseItems[U_RIGHTHAND].Dura := msg.Recog
                if (_ui?.Inv != null && !_ui.Inv.UseItems[Inventory.U_RIGHTHAND].Empty)
                    _ui.Inv.UseItems[Inventory.U_RIGHTHAND].Dura = recog;
                return true;

            // ---------- @4251 SM_MOVEFAIL ----------
            case MsgId.SM_MOVEFAIL:
                {
                    // @4253 ActionFailed：取消本地已发出的移动（台湾把"走到一半被拒"拉回原位）
                    _player?.CancelMove();
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    if (recog == _myRecog) PlaceSelf(param, tag, series & 0xFF, Hibyte(series));
                    else
                    {
                        actor = FindActor(recog);
                        if (actor != null)
                        {
                            actor.X = param;
                            actor.Y = tag;
                            actor.Dir = series & 0xFF;
                            actor.Action = 0;
                        }
                    }
                    return true;
                }

            // ---------- @4265 SM_BUTCH ----------
            case MsgId.SM_BUTCH:
                {
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    if (recog != _myRecog)
                    {
                        actor = FindActor(recog);
                        // 台湾 ClMain.pas@4269-4270 是 `if actor <> nil then` —— 不建 actor
                        if (actor == null) return true;
                        if (desc.Length >= RecordCodec.CHAR_DESC_SIZE) actor.SetFeature(feature);
                        // 台湾 ClMain.pas@4271-4274 `actor.SendMsg(SM_SITDOWN, ...)`：同样走消息队列
                        actor.SendMsg(MsgId.SM_SITDOWN, a2 =>
                        {
                            a2.Action = 7;
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                        });
                    }
                    else
                    {
                        _player?.Sitdown();
                    }
                    return true;
                }

            // ---------- @4278 SM_SITDOWN ----------
            case MsgId.SM_SITDOWN:
                {
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    if (recog != _myRecog)
                    {
                        actor = FindActor(recog);
                        // 台湾 ClMain.pas@4282-4283 是 `if actor <> nil then` —— 不建 actor
                        if (actor == null) return true;
                        if (desc.Length >= RecordCodec.CHAR_DESC_SIZE) actor.SetFeature(feature);
                        // 台湾 ClMain.pas@4284-4287：actor.SendMsg(SM_SITDOWN, ...) 走消息队列
                        actor.SendMsg(MsgId.SM_SITDOWN, a2 =>
                        {
                            a2.Action = 7;
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                        });
                    }
                    else _player?.Sitdown();
                    return true;
                }

            // ---------- @4292 SM_HIT / HEAVYHIT / POWERHIT / LONGHIT / WIDEHIT / CROSSHIT / BIGHIT / FIREHIT ----------
            case MsgId.SM_HIT:
            case MsgId.SM_HEAVYHIT:
            case MsgId.SM_POWERHIT:
            case MsgId.SM_LONGHIT:
            case MsgId.SM_WIDEHIT:
            case MsgId.SM_CROSSHIT:
            case MsgId.SM_BIGHIT:
            case MsgId.SM_FIREHIT:
                if (recog != _myRecog)                         // @4302
                {
                    actor = FindActor(recog);
                    // 台湾 ClMain.pas@4303-4304：`if actor <> nil then` —— 不存在的 actor 直接跳过，
                    // **绝不** NewActor。此前这里 `NewActor(recog, param, tag, series, 0, 0)` 会以
                    // feature=0 建出空壳，先被画成默认男裸体（召唤神兽/新怪进场时最明显）。
                    if (actor == null) return true;
                    // 台湾 ReadyAction@1178-1182：XX/YY/Dir 在消息被取出时才落地
                    int hpx = param, hpy = tag, hdir = series & 0xFF;
                    // 台湾 ClMain.pas@4302-4314 只发消息，动作帧与命中编号都在 ReadyAction@1185 + CalcActorFrame
                    // 里落地；整体入队，避免「上一刀没播完就串下一刀」。
                    int pident2 = m.Ident, pBodyLen = body.Length;
                    int pHitNo = pident2 == MsgId.SM_POWERHIT ? 1
                               : pident2 == MsgId.SM_LONGHIT ? 2
                               : pident2 == MsgId.SM_WIDEHIT ? 3
                               : pident2 == MsgId.SM_FIREHIT ? 4
                               : pident2 == MsgId.SM_CROSSHIT ? 6 : 0;
                    actor.SendMsg(pident2, a2 =>
                    {
                        a2.X = hpx;
                        a2.Y = hpy;
                        a2.Dir = hdir;
                        // 台湾 TActor.ReadyAction@1185 `CurrentAction := msg.Ident` + CalcActorFrame 的 case：
                        //   SM_HEAVYHIT → HA.ActHeavyHit(start 264)、SM_BIGHIT → HA.ActBigHit(start 328)、
                        //   其余 SM_*HIT → HA.ActHit(start 200)。三套帧段不同，之前统一按攻击画会串图。
                        a2.Action = pident2 == MsgId.SM_HEAVYHIT ? 8
                                  : pident2 == MsgId.SM_BIGHIT ? 9 : 3;
                        a2.WarMode = true;                       // Actor.pas@2648/@2684/@2694 WarMode := TRUE
                        a2.WarModeTime = Environment.TickCount;
                        a2.ActFrame = 0;
                        a2.ActTick = Environment.TickCount;
                        // Actor.pas@2650-2675：命中编号 + BoHitEffect（画 HitEffectBase 那一套打击光效）
                        a2.BoHitEffect = pHitNo > 0;
                        a2.HitEffectNumber = pHitNo;
                        a2.HitEffectTick = Environment.TickCount;
                        if (pHitNo > 0) a2.MagLight = 2;         // @2652 MagLight := 2
                        // @4311-4314 SM_HEAVYHIT 附 body → BoDigFragment（挖肉碎块）
                        if (pident2 == MsgId.SM_HEAVYHIT)
                            a2.BoDigFragment = pBodyLen > 0;
                    });
                }
                else
                {
                    // 自己：服务端确认了这一刀，本地把动作切到攻击帧（朝向取 Series）
                    if (_player != null)
                    {
                        _player.Dir = series & 0xFF;
                        _player.PlayOnce(m.Ident == MsgId.SM_HEAVYHIT ? HumPlayer.ActionKind.HeavyHit
                                       : m.Ident == MsgId.SM_BIGHIT ? HumPlayer.ActionKind.BigHit
                                       : HumPlayer.ActionKind.Attack);
                        int hitNoSelf = m.Ident == MsgId.SM_POWERHIT ? 1
                                      : m.Ident == MsgId.SM_LONGHIT ? 2
                                      : m.Ident == MsgId.SM_WIDEHIT ? 3
                                      : m.Ident == MsgId.SM_FIREHIT ? 4
                                      : m.Ident == MsgId.SM_CROSSHIT ? 6 : 0;
                        _player.BoHitEffect = hitNoSelf > 0;
                        _player.HitEffectNumber = hitNoSelf;
                        _player.HitEffectTick = Environment.TickCount;
                        if (hitNoSelf > 0) _player.MagLight = 2;
                        // 台湾 ClMain.pas@3823 `Myself.BoDigFragment := TRUE`（附 body 时）：
                        // 本人挖矿/割肉，Run@2803-2815 在 frame=5 建 TMapEffect 碎石。
                        // 必须放在 PlayOnce 之后 —— PlayOnce 会把 AnimFrame 归 0。
                        if (m.Ident == MsgId.SM_HEAVYHIT)
                            _player.BoDigFragment = body.Length > 0;
                    }
                }
                return true;

            // ---------- @4318 SM_FLYAXE ----------
            case MsgId.SM_FLYAXE:
                {
                    byte[] mbw = DecodeBuffer(body, RecordCodec.BODY_W_SIZE);
                    RecordCodec.DecodeBodyW(mbw, out int p1, out int p2, out int t1, out int t2);
                    actor = FindActor(recog);
                    if (actor != null)
                    {
                        // 台湾 ProcMsg@1221-1233：SM_FLYAXE 同样走 ReadyAction（@1178-1182 落坐标 + 动作）
                        int px = p1, py = p2, ptrecog = MakeLong(t1, t2);
                        actor.SendMsg(MsgId.SM_FLYAXE, a2 =>
                        {
                            a2.TargetX = px;
                            a2.TargetY = py;
                            a2.TargetRecog = ptrecog;
                            a2.Action = 3;
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                        });
                    }
                    return true;
                }

            // ---------- @4335 SM_LIGHTING ----------
            case MsgId.SM_LIGHTING:
                {
                    byte[] wl = DecodeBuffer(body, RecordCodec.BODY_WL_SIZE);
                    RecordCodec.DecodeBodyWL(wl, out int l1, out int l2, out int t1, out int t2);
                    actor = FindActor(recog);
                    if (actor != null)
                    {
                        // 台湾 ProcMsg@1221-1233：SM_LIGHTING 走 ReadyAction（@1093 特判 + @1178-1182 落坐标）
                        int px = l1, py = l2, ptrecog = t1, pmagic = t2;
                        actor.SendMsg(MsgId.SM_LIGHTING, a2 =>
                        {
                            a2.TargetX = px;
                            a2.TargetY = py;
                            a2.TargetRecog = ptrecog;
                            a2.MagicNum = pmagic;
                            a2.Action = 4;
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                        });
                    }
                    return true;
                }

            // ---------- @4354 SM_GROUPPOS ----------
            case MsgId.SM_GROUPPOS:
                {
                    byte[] mbw = DecodeBuffer(body, RecordCodec.BODY_W_SIZE);
                    RecordCodec.DecodeBodyW(mbw, out _, out _, out _, out _);
                    // 台湾 ClMain.pas@4356-4377 只做两件事：
                    //   ① actor 存在就 `actor.BoOpenHealth := TRUE`（@4359-4361）；
                    //   ② 非本人时把 Recog/x/y/LastTick 写进 ViewList[] 坐标缓存（@4362-4376）。
                    // 台湾**从不**在这里 NewActor，也**不写** actor.X/Y（那是 ViewList 里的坐标）。
                    //
                    // 本地此前缺 ViewList，就退化成「找不到 actor 就 NewActor(recog,param,tag,0,0,0)
                    // 建个 feature=0 的空壳来装坐标」，两个后果都已实机可见：
                    //   ① 召唤神兽：SM_GROUPPOS 比 SM_DIGUP/SM_TURN 早到，空壳 race=0/appr=0 被画成
                    //      默认男裸体，等 SM_TURN 的 35 字节 body 补齐 Feature 才变神兽；
                    //   ② `actor.X = param; actor.Y = tag` 直接把 actor 坐标改成消息里的 ViewList 坐标，
                    //      表现为瞬移跳格（原版从不这么做）。
                    actor = FindActor(recog);
                    if (actor != null) actor.BoOpenHealth = true;   // @4359-4361
                    if (recog != _myRecog && actor != null)         // @4362-4376（ViewList.LastTick 折叠）
                    {
                        actor.LastTick = Environment.TickCount;
                    }
                    return true;
                }

            // ---------- @4379 SM_SPELL ----------
            case MsgId.SM_SPELL:
                {
                    // @4381 UseMagicSpell(Recog{who}, Series{effectnum}, Param{tx}, Tag{y}, Str_ToInt(body,0))
                    Log($"[SpellRecv] who={recog} effectnum={series} tx={param} ty={tag} body={body}");
                    int sEff = series, sTx = param, sTy = tag, sMagic = ParseInt(body, 0);
                    if (recog != _myRecog)
                    {
                        // 台湾 ClMain.pas@4381 走 PlayScene.SendMsg(SM_SPELL, ...) 入队；
                        // ReadyAction@1162-1177 只改 Dir 和 CurMagic，**不动坐标**（@1178-1182 是 else 分支）。
                        // 动作帧在 THumActor.CalcActorFrame@2698-2729 才展开。
                        actor = FindActor(recog);
                        if (actor != null)
                        {
                            int sDir = GetFlyDirection(actor.X, actor.Y, sTx, sTy) & 7;
                            actor.SendMsg(MsgId.SM_SPELL, a2 =>
                            {
                                a2.Dir = sDir;
                                a2.SpellEffectNumber = sEff;
                                a2.TargetX = sTx;
                                a2.TargetY = sTy;
                                a2.MagicNum = sMagic;
                                a2.Action = 4;              // HA.ActSpell（start 392 / 6 帧 / skip 2 / ftime 60）
                                a2.ActFrame = 0;
                                a2.ActTick = Environment.TickCount;
                                a2.CurEffFrame = 0;
                                a2.BoUseMagic = true;
                                // @1170 CurMagic.ServerMagicCode := -1（这次施法还没开火）——
                                // ProcHurryMsg@1282 就是靠它非 0 才肯把 SM_MAGICFIRE 消化掉
                                a2.MagicServerCode = -1;
                                // @2706-2723：MagLight 与 SpellFrame 按 EffectNumber 分支
                                a2.MagLight = (sEff == 22) ? 4 : 2;
                                a2.SpellFrame = (sEff == 26) ? 20 : (sEff == 35) ? 15 : 10;
                                a2.WarMode = true;          // @2726-2727
                                a2.WarModeTime = Environment.TickCount;
                            });
                        }
                    }
                    else
                    {
                        if (_player != null)
                        {
                            // 台湾 ClMain.pas@2140 `adir := GetFlyDirection(actor.XX, actor.YY, targetx, targety)`
                            _player.Dir = GetFlyDirection((int)MathF.Round(_player.GridX),
                                                          (int)MathF.Round(_player.GridY), sTx, sTy) & 7;
                            // 台湾 THumActor.CalcActorFrame@2698-2729（本人与远端同一套）：
                            //   case CurMagic.EffectNumber of
                            //      22: MagLight := 4; SpellFrame := 10;
                            //      26: MagLight := 2; SpellFrame := 20; frametime := frametime div 2;
                            //      35: MagLight := 2; SpellFrame := 15;
                            //   else MagLight := 2; SpellFrame := DEFSPELLFRAME(10);
                            // 这三个是「本次施法的消息数据」，先落地；CurEffFrame := 0 / BoUseMagic := TRUE
                            // 由 PlayOnce 在动作真正起步时置（消息排队时不能提前生效）。
                            // 本人侧此前只调 PlayOnce，这一整套都缺 —— 于是身上不叠施法魔法图案，
                            // 施法动作也被当普通 6 帧匀速播完（@2908-2918 的 CurEffFrame 门控完全没有）。
                            _player.SpellEffectNumber = sEff;
                            _player.MagLight = (sEff == 22) ? 4 : 2;
                            _player.SpellFrame = (sEff == 26) ? 20 : (sEff == 35) ? 15 : 10;
                            _player.SpellFTimeOverride = (sEff == 26) ? 30.0 : 0.0;   // @2714 frametime div 2
                            _player.PlayOnce(HumPlayer.ActionKind.Spell);
                        }
                        _lastMagicEffect = new MagicEffect(sEff, sTx, sTy, sMagic, Environment.TickCount);
                    }
                    return true;
                }

            // ---------- @4383 SM_MAGICFIRE ----------
            case MsgId.SM_MAGICFIRE:
                {
                    byte[] p = DecodeBuffer(body, 4);
                    int param4 = p.Length >= 4 ? RecordCodec.I32(p, 0) : 0;
                    // @4386 UseMagicFire(Recog, Lobyte(Series){efftype}, Hibyte(Series){effnum}, Param{tx}, Tag{y}, param)
                    // 台湾 UseMagicFire@2160 只 SendMsg(SM_MAGICFIRE, target, efftype, effnum, targetx, targety, '', sound)，
                    // 真正的 CurMagic 更新在 ProcHurryMsg@1281-1293，且要求 CurMagic.ServerMagicCode <> 0 ——
                    // 也就是说「开火」不建特效、不换动作，只给正在播的施法动作挂数据。
                    int mEffType = Lobyte(series), mEffNum = Hibyte(series), mTx = param, mTy = tag;
                    if (recog != _myRecog)
                    {
                        actor = FindActor(recog);
                        if (actor != null)
                            actor.SendMsg(MsgId.SM_MAGICFIRE, a2 =>
                            {
                                a2.MagicServerCode = 111;      // @1283
                                a2.MagicTarget = param4;       // @1284 CurMagic.Target := msg.x
                                a2.MagicEffectType = mEffType; // @1286 msg.y
                                a2.SpellEffectNumber = mEffNum; // @1287 msg.dir
                                a2.TargetX = mTx;              // @1288 msg.feature
                                a2.TargetY = mTy;              // @1289 msg.state
                                a2.MagicRecusion = true;       // @1290
                            });
                    }
                    else
                    {
                        // 本人没有 RemoteActor 队列；台湾本人也走 @799 ProcHurryMsg，时序差一帧，这里保留立即建特效。
                        UseMagicFire(recog, mEffType, mEffNum, mTx, mTy, param4);
                    }
                    // 台湾 ClMain.pas@2152-2166 UseMagicFire 末尾无条件 `MagicTarget := nil;` ——
                    // 所以 MagicTarget 的生命周期只有「点下施法 → 服务端把法术真正打出来」这一段
                    // （本人施法动作 10×60ms=600ms），不是一直留到下次施法。
                    // @1608 的目标提亮因此只在锁定的那一小段可见，鼠标移开后目标也会在开火时灭。
                    _magicTargetRecog = 0;                                        // @2165
                    return true;
                }

            // ---------- @4388 SM_MAGICFIRE_FAIL ----------
            case MsgId.SM_MAGICFIRE_FAIL:
                // @4390 UseMagicFireFail → actor.SendMsg(SM_MAGICFIRE_FAIL, 0,0,0,0,0,'',0)
                // ProcHurryMsg@1295-1297 只把 CurMagic.ServerMagicCode 清零（撤销这次开火），
                // 施法动作本身照常播完（BoUseMagic 不变），所以这里不能 Action = 0。
                if (recog != _myRecog)
                {
                    actor = FindActor(recog);
                    if (actor != null)
                        actor.SendMsg(MsgId.SM_MAGICFIRE_FAIL, a2 => { a2.MagicServerCode = 0; });
                }
                // 台湾 ClMain.pas@2168-2177 UseMagicFireFail 末尾同样 `MagicTarget := nil;`
                _magicTargetRecog = 0;                                            // @2176
                return true;

            // ---------- @4393 SM_NORMALEFFECT ----------
            case MsgId.SM_NORMALEFFECT:
                // @4396 UseNormalEffect(Series{帧号}, Param{X}, Tag{Y})
                UseNormalEffect(series, param, tag);
                return true;

            // ---------- @4400 SM_OUTOFCONNECTION ----------
            case MsgId.SM_OUTOFCONNECTION:
                {
                    Log("[Game] SM_OUTOFCONNECTION：服务端强制断开");
                    // 台湾 ClMain.pas@4400-4407：
                    //   DoFastFadeOut := FALSE; DoFadeIn := FALSE; DoFadeOut := FALSE;
                    //   FrmDlg.DMessageDlg ('服务器连接被强行中断。\连接时间可能超过限制，\或者用户请求重新连接。', [mbOk]);
                    //   Close;
                    // ① 三个淡出标志是 TFrmMain 的全局字段（ClMain.pas@479-481），本地淡出只活在 LoginScene
                    //    （_doFadeOut / _doFadeIn / _doFastFadeOut），游戏内没有对应对象，故这三行本地无需动作；
                    //    且 LoginScene.Draw 里 DrawFade(@1135) 在 DrawMessage(@1133) 之前，
                    //    消息框画在压暗层之上，不会被压黑遮住。
                    // ② 必须带 exitAfterOk:true —— 原文 @4406 的 Close 是关整个客户端。
                    //    漏掉它，点「确定」只把框关掉（CloseMessage 里 exit=false、cb=null 什么都不做），
                    //    客户端停在断线画面上不动，与台湾不一致。
                    // ③ 顺序必须「先 _inGame=false 再 ShowMessage」：LoginScene.Update/Draw 只在 !_inGame 时
                    //    才跑（Game1.cs@2544/@3712），先弹框后置假的话 _msgOpen 设了也画不出来。
                    _net?.Close();
                    _inGame = false;
                    _login?.ShowMessage("服务器连接被强行中断。\n连接时间可能超过限制，\n或者用户请求重新连接。", true);
                    return true;
                }

            // ---------- @4409 SM_DEATH / SM_NOWDEATH ----------
            case MsgId.SM_DEATH:
            case MsgId.SM_NOWDEATH:
                {
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    actor = FindActor(recog);
                    if (actor != null)
                    {
                        actor.Hp = 0;
                        int dpx = param, dpy = tag;
                        // 台湾 ProcMsg@1221-1224：SM_DEATH / SM_NOWDEATH 也走 ReadyAction，@1195-1197 才
                        // Death := TRUE + ActorDied。Death 后画帧固定取 ActDie（LoadSurface），
                        // CurrentAction 由 Run@2127 归 0，所以这里直接把 Action 置 0，
                        // 让队列里的 SM_ALIVE / SM_SKELETON 还能继续出队（ProcMsg 对 Death 只放行它们）。
                        actor.SendMsg(MsgId.SM_DEATH, a2 =>
                        {
                            a2.X = dpx;
                            a2.Y = dpy;
                            a2.Dead = true;
                            a2.Action = 0;
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                        });
                    }
                    else
                    {
                        // 台湾 ClMain.pas@4420-4421：actor = nil 时转 `PlayScene.SendMsg(SM_DEATH, ...,
                        // msg.Series{damage})`，由 PlayScn 白名单建 actor 并 `NewActor(..., Lobyte(cdir), ...)`
                        // —— 方向取自 Series。此前传 0 会丢掉朝向。
                        actor = NewActor(recog, param, tag, series, feature, status);
                        actor.Dead = true;
                        actor.Action = 0;
                    }
                    if (recog == _myRecog)
                    {
                        _me.Hp = 0;
                        if (_player != null) _player.ChrLight = Hibyte(series);   // @2012 公共段
                        // @1036-1043 SM_DEATH 定格 ActDie 末帧；@1044-1050 SM_NOWDEATH 播满 4 帧
                        _player?.Die(m.Ident == MsgId.SM_DEATH);
                    }
                    return true;
                }

            // ---------- @4424 SM_SKELETON ----------
            case MsgId.SM_SKELETON:
                {
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    actor = FindActor(recog);
                    if (actor == null) actor = NewActor(recog, 0, 0, 0, feature, status);
                    actor.Hp = param;                          // @4427 Param{HP}
                    actor.MaxHp = tag;                         // Tag{maxHP}
                    // 台湾 ProcMsg@1221-1225：SM_SKELETON 也走 ReadyAction；@1189-1193 才
                    // CurrentAction := SM_SKELETON + Skeleton := TRUE（Death 状态下唯一允许执行的动作）
                    actor.SendMsg(MsgId.SM_SKELETON, a2 =>
                    {
                        a2.Dead = true;
                        a2.Skeleton = true;
                        a2.Action = 6;
                        a2.ActFrame = 0;
                        a2.ActTick = Environment.TickCount;
                    }, true);
                    if (recog == _myRecog)
                    {
                        _me.Hp = param; _me.MaxHp = tag;
                        if (_player != null) _player.ChrLight = Hibyte(series);   // @2012 公共段
                    }
                    return true;
                }

            // ---------- @4429 SM_ALIVE ----------
            case MsgId.SM_ALIVE:
                {
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    actor = FindActor(recog);
                    if (actor != null)
                    {
                        actor.Hp = param;
                        actor.MaxHp = tag;
                        // 台湾 ReadyAction@1069-1072：SM_ALIVE 先 Death := FALSE; Skeleton := FALSE，
                        // 所以它是 Death 状态下唯一能进 @1074 分支的动作（ProcMsg 队列里允许执行）
                        actor.SendMsg(MsgId.SM_ALIVE, a2 =>
                        {
                            a2.Dead = false;
                            a2.Skeleton = false;
                            a2.Action = 0;
                            a2.ActFrame = 0;
                            a2.ActTick = Environment.TickCount;
                        }, true);
                    }
                    if (recog == _myRecog)
                    {
                        _me.Hp = param;
                        _me.MaxHp = tag;
                        if (_player != null) _player.ChrLight = Hibyte(series);   // @2012 公共段
                        _player?.Revive();
                    }
                    return true;
                }

            // ---------- @4435 SM_ABILITY ----------
            case MsgId.SM_ABILITY:
                {
                    // 台湾 Myself 在 ResetGameVariables@2871 被置 nil，SM_LOGON(@4042 PlayScene.SendMsg) 才新建；
                    // 但服务端这五包（ObjBase.pas@8777-8781）与 SM_LOGON 的先后不可假定。
                    // 这里属性是**真实数据**，一到就必须有落脚对象，否则 _me.Gold 直接 NPE、整包作废，
                    // 等 SM_LOGON 再建出来就是默认 HP5/MP500 —— 表现为「等级属性都不对」。
                    if (_me == null) EnsureMe();
                    // @4437-4438 Myself.Gold := msg.Recog; Myself.Job := msg.Param;
                    _me.Gold = recog;
                    _me.Job = param;
                    // @4439 DecodeBuffer(body, @Myself.Abil, sizeof(TAbility))
                    byte[] ab = DecodeBuffer(body, RecordCodec.ABILITY_SIZE);
                    ApplyAbility(ab);
                    return true;
                }

            // ---------- @4449 SM_SUBABILITY ----------
            case MsgId.SM_SUBABILITY:
                {
                    if (_me == null) EnsureMe();   // 同 SM_ABILITY：与 SM_LOGON 先后不可假定
                    // @4451-4457 六个 Lobyte/Hibyte 拆分
                    _me.HitPoint = Lobyte(param);
                    _me.SpeedPoint = Hibyte(param);
                    _me.AntiPoison = Lobyte(tag);
                    _me.PoisonRecover = Hibyte(tag);
                    _me.HealthRecover = Lobyte(series);
                    _me.SpellRecover = Hibyte(series);
                    _me.AntiMagic = Lobyte(Loword(recog));
                    return true;
                }

            // ---------- @4460 SM_DAYCHANGING ----------
            case MsgId.SM_DAYCHANGING:
                {
                    // @4462-4465 DayBright / DarkLevel / ViewFog
                    UiGlobal.DayBright = param;
                    UiGlobal.DarkLevel = tag;
                    UiGlobal.ViewFog = UiGlobal.DarkLevel != 0;
                    RefreshMapInfo();
                    return true;
                }

            // ---------- @4468 SM_WINEXP ----------
            case MsgId.SM_WINEXP:
                _me.Exp = recog;                              // @4470 Myself.Abil.Exp := msg.Recog
                AddChatBoardString($"{param} 经验值增加。", 0xFFFFFF, 0xFF0000);   // @4472-4473
                return true;

            // ---------- @4476 SM_LEVELUP ----------
            case MsgId.SM_LEVELUP:
                AddSysMsg("升级!");                            // @4478
                return true;

            // ---------- @4481 SM_HEALTHSPELLCHANGED ----------
            case MsgId.SM_HEALTHSPELLCHANGED:
                actor = FindActor(recog);
                if (actor != null)                             // @4484-4491
                {
                    actor.Hp = param;
                    actor.Mp = tag;
                    actor.MaxHp = series;
                }
                if (recog == _myRecog)
                {
                    _me.Hp = param;
                    _me.Mp = tag;
                    _me.MaxHp = series;
                }
                return true;

            // ---------- @4494 SM_STRUCK ----------
            case MsgId.SM_STRUCK:
                {
                    byte[] wl = DecodeBuffer(body, RecordCodec.BODY_WL_SIZE);
                    RecordCodec.DecodeBodyWL(wl, out int l1, out int l2, out int t1, out int t2);
                    actor = FindActor(recog);
                    if (actor != null)
                    {
                        // @4501-4502 自己且名字色 = 249（中毒标记）时记下受击时间
                        if (recog == _myRecog)
                        {
                            if (_me.NameColor == 249) _latestStruckTimeMs = Environment.TickCount64;
                            _me.Hp = param;
                            _me.MaxHp = tag;
                        }
                        actor.Hp = param;
                        actor.MaxHp = tag;
                        // @4507-4509 actor.UpdateMsg(SM_STRUCK, lTag2, 0, Series{damage}, lParam1, lParam2, '', lTag1)
                        actor.StruckDamage = series;
                        actor.BoShowHpText = true;   // 被攻击后才显示头顶文字血量
                        actor.TargetX = l1;
                        actor.TargetY = l2;
                        actor.TargetRecog = t1;
                        // @4507-4509 UpdateMsg 的最后一参 sound = wl.lTag1（原文注释「打自己的人的代码」），
                        // Actor.pas@1848/@1888/@1916 用它 FindActor(HiterCode) 反查攻击者武器 → 受击音。
                        actor.HiterCode = t1;
                        actor.EffectParam = t2;
                        if (recog == _myRecog)
                        {
                            // 自己：台湾 @4500-4502 只记 LatestStruckTime、不 CancelAction，
                            // 消息进 MsgList 由 ProcMsg 等当前动作播完；本地由 HumPlayer 的队列承担。
                            _player?.PlayOnce(HumPlayer.ActionKind.Struck);
                            if (_player != null) _player.HiterCode = t1;   // 同上：本人受击音按攻击者武器选
                        }
                        else if (actor.Dead || actor.Skeleton)
                        {
                            // 台湾 ReadyAction@1074-1194：Death 状态下除 SM_SKELETON 一律不处理
                            actor.ClearMsgList();
                        }
                        else
                        {
                            // 台湾 ClMain.pas@4503-4505 `if actor.CanCancelAction then actor.CancelAction`：
                            //  CanCancelAction@2338-2344 = (CurrentAction = SM_HIT) and not BoUseEffect，
                            //  而 BoUseEffect@492 全库只有声明与 @2342 一次读取、从无赋值（恒 FALSE），
                            //  实际等价于「正在砍这一刀才允许打断」。
                            //  CancelAction@2346-2350 = CurrentAction := 0 + LockEndFrame := TRUE。
                            // 其余情况只把消息追加进 MsgList（UpdateMsg@941-949），不动当前动作，
                            // 由 ProcMsg@1211 等 CurrentAction 归 0 再取（@1216-1220 ReadyAction）。
                            int pSeries = series, pT2 = t2;
                            // UpdateMsg 而非 SendMsg：台湾 @4507 是 actor.UpdateMsg(SM_STRUCK, ...)，
                            // 连续受击只保留最新一条，不能排队逐条播。
                            actor.UpdateMsg(MsgId.SM_STRUCK, a2 =>
                            {
                                a2.StruckDamage = pSeries;
                                a2.EffectParam = pT2;
                                a2.Action = 5;
                                a2.ActFrame = 0;
                                a2.ActTick = Environment.TickCount;
                                // Actor.pas@2756-2757：受击动作开始瞬间 genanicounttime 重置、受击气泡帧归零
                                a2.GenAniCountTime = Environment.TickCount;
                                a2.CurBubbleStruck = 0;
                            });
                            if (actor.Action == 3)          // ActionKind.Attack = SM_HIT
                            {
                                actor.Action = 0;                       // @2347 CurrentAction := 0
                                actor.ActTick = Environment.TickCount;
                                actor.LockEndFrame = true;              // @2349 LockEndFrame := TRUE
                                actor.LockEndFrameUntil = (Environment.TickCount / 100 + 1) * 100;
                            }
                        }
                    }
                    return true;
                }

            // ---------- @4515 SM_CHANGEFACE ----------
            case MsgId.SM_CHANGEFACE:
                actor = FindActor(recog);
                if (actor != null)                                 // @4518-4524
                {
                    byte[] desc = DecodeBuffer(body, RecordCodec.CHAR_DESC_SIZE);
                    RecordCodec.DecodeCharDesc(desc, out int feature, out int status);
                    actor.WaitForRecogId = MakeLong(param, tag);
                    actor.WaitForFeature = feature;
                    actor.WaitForStatus = status;
                    AddChangeFace(actor.WaitForRecogId);
                }
                return true;

            // ---------- @4527 SM_OPENHEALTH ----------
            case MsgId.SM_OPENHEALTH:
                actor = FindActor(recog);
                Log($"[DBG-HEALTH] open recog={recog} param={param} tag={tag} actor={(actor == null ? "null" : "ok")}");
                if (recog == _myRecog)
                {
                    _player.BoOpenHealth = true;                     // @4535
                }
                else if (actor != null)
                {
                    actor.Hp = param;                                // @4532-4533
                    actor.MaxHp = tag;
                    actor.BoOpenHealth = true;
                }
                return true;

            // ---------- @4540 SM_CLOSEHEALTH ----------
            case MsgId.SM_CLOSEHEALTH:
                actor = FindActor(recog);
                if (actor != null) actor.BoOpenHealth = false;
                if (recog == _myRecog) _player.BoOpenHealth = false;
                return true;

            // ---------- @4547 SM_INSTANCEHEALGUAGE ----------
            case MsgId.SM_INSTANCEHEALGUAGE:
                actor = FindActor(recog);
                if (actor != null)
                {
                    actor.Hp = param;
                    actor.MaxHp = tag;
                    actor.BoInstanceOpenHealth = true;
                    actor.OpenHealthTime = 2000;                    // @4554 2 * 1000
                    actor.OpenHealthStart = Environment.TickCount;
                }
                if (recog == _myRecog && _player != null)
                {
                    _me.Hp = param;
                    _me.MaxHp = tag;
                    _player.BoInstanceOpenHealth = true;
                    _player.OpenHealthTime = 2000;
                    _player.OpenHealthStart = (uint)Environment.TickCount;
                }
                return true;

            // ---------- @4559 SM_BREAKWEAPON ----------
            case MsgId.SM_BREAKWEAPON:
                // @4561-4564 actor is THumActor → THumActor(actor).DoWeaponBreakEffect
                actor = FindActor(recog);
                // @4561-4564：actor := PlayScene.FindActor(msg.Recog);
                //            if actor <> nil then if actor is THumActor then DoWeaponBreakEffect;
                // 本地 THumActor 对应 Feature 低字节 race = 0（人形）；NPC(race 50) 与怪物都不是 THumActor，
                // 台湾对它们什么都不做，所以这里同样只对人形触发（本人另走下面 _player 分支）。
                if (actor != null && recog != _myRecog)
                {
                    actor.BrokenWeapon = true;
                    if ((actor.Feature & 0xFF) == 0) actor.StartWeaponBreakEffect();
                }
                if (recog == _myRecog)
            {
                _weaponBroken = true;
                // G7：台湾 Actor.pas@2839-2843 DoWeaponBreakEffect → BoWeaponEffect := TRUE; CurWpEffect := 0
                _player?.StartWeaponBreakEffect();
            }
                return true;

            // ---------- @4568 SM_CRY / SM_GROUPMESSAGE / SM_GUILDMESSAGE / SM_WHISPER / SM_SYSMESSAGE ----------
            case MsgId.SM_CRY:
            case MsgId.SM_GROUPMESSAGE:
            case MsgId.SM_GUILDMESSAGE:
            case MsgId.SM_WHISPER:
            case MsgId.SM_SYSMESSAGE:
                {
                    string str = (m.Ident == MsgId.SM_SYSMESSAGE ? EdCode.DecodeStringAuto(body) : EdCode.DecodeSayAuto(body));          // @4574（混合通道：cp950/GBK 择优）
                    if (m.Ident == MsgId.SM_SYSMESSAGE)
                        Log($"[Chat] SM_SYSMESSAGE 到达 param={param}(fg={Lobyte(param)},bg={Hibyte(param)}) str=\"{str}\"");
                    // 台湾 @4568-4578 直接把这条广播 AddChatBoardString 上屏，没有任何「是不是自己刚说的」过滤：
                    // 客户端 SendSay 只发 CM_SAY、不本地回显，显示完全由服务端这条广播承担
                    //（ObjBase.pas@11723-11724 CryCry / @11733 inherited Say 都只发一次，且 SendRefMsg 会发回自己）。
                    // 本地之前为了兜「服务端不回包」多做了一次本地回显，再用文本/结构比对去吞回执，反而吞不干净，
                    // 一条 `!` 就被画成两份。现已按台湾原版删掉回显，这里直接上屏。
                    AddChatBoardString(str, GetRGB(Lobyte(param)), GetRGB(Hibyte(param)));   // @4575
                    if (m.Ident == MsgId.SM_GUILDMESSAGE)
                        _ui?.AddGuildChat(str);                          // @4576-4577
                    return true;
                }

            // ---------- @4580 SM_HEAR ----------
            case MsgId.SM_HEAR:
                {
                    string str = EdCode.DecodeSayAuto(body);          // @4581（混合通道）
                    Log($"[Chat] SM_HEAR recog={recog} param={param} str=\"{str}\"");
                    // 台湾 @4580-4588 同样直接上屏，不做自己刚说过就去重的过滤（见 SM_CRY 那一组的说明）
                    AddChatBoardString(str, GetRGB(Lobyte(param)), GetRGB(Hibyte(param)));   // @4583
                    actor = FindActor(recog);
                    // 台湾 @4585-4586 是 `actor.Say(str)`：TActor.Say@2365 会设 SayTime 并按 150px
                    // 逐字符折行（MAXSAY=5 行）。本地原先只写 SayText 不填 SayTime/行宽，
                    // 绘制端拿不到行数据，远端说话气泡一句都出不来。
                    if (actor != null) SayActor(actor, str);              // @4585-4586
                    if (recog == _myRecog) SaySelf(str);
                    return true;
                }

            // ---------- @4589 SM_USERNAME ----------
            case MsgId.SM_USERNAME:
                {
                    if (recog == _myRecog) EnsureMe();  // 名字是真实数据，先保证落脚对象并同步给面板
                    string str = EdCode.DecodeStringData(body);         // @4589 角色名来自 DB（GBK），必须 936；原先 Auto 严格优先 950 会把「英雄网络」解成「荎倯厍厘」
                    actor = FindActor(recog);
                    if (actor != null)                                   // @4593-4596
                    {
                        actor.DescUserName = MirSocket.GetValidStr3(str, out string nm, '\\');
                        actor.UserName = nm;
                        actor.NameColor = GetRGB(param);
                    }
                    if (recog == _myRecog && _me != null)
                    {
                        _me.DescUserName = MirSocket.GetValidStr3(str, out string nm, '\\');
                        _me.UserName = nm;
                        _me.NameColor = GetRGB(param);
                        // 台湾 Savebags 文件名 = '.\Data\' + ServerName + '.' + CharName + '.itm'（ClMain.pas@1524）。
                        // 角色名正是这里下发的 UserName，服务器名来自 SM_SELECTSERVER_OK 存进的 MirSocket.ServerName。
                        _ui?.SetBagFile(_net != null ? _net.ServerName : "", _me.UserName);
                    }
                    return true;
                }

            // ---------- @4599 SM_CHANGENAMECOLOR ----------
            case MsgId.SM_CHANGENAMECOLOR:
                if (recog == _myRecog) EnsureMe();
                actor = FindActor(recog);
                if (actor != null) actor.NameColor = GetRGB(param);      // @4602-4603
                if (recog == _myRecog && _me != null) _me.NameColor = GetRGB(param);
                return true;

            // ---------- @4607 SM_HIDE / SM_GHOST / SM_DISAPPEAR ----------
            case MsgId.SM_HIDE:
            case MsgId.SM_GHOST:
            case MsgId.SM_DISAPPEAR:
                if (_myRecog != recog)                                   // @4611-4612
                {
                    // PlayScene.SendMsg(SM_HIDE, Recog, Param{x}, Tag{y}, 0, 0, 0, 0, '')
                    DelActor(recog);
                }
                return true;

            // ---------- @4615 SM_DIGUP ----------
            case MsgId.SM_DIGUP:
                {
                    byte[] wl = DecodeBuffer(body, RecordCodec.BODY_WL_SIZE);
                    RecordCodec.DecodeBodyWL(wl, out int l1, out int l2, out int t1, out _);
                    actor = FindActor(recog);
                    if (actor == null)                                   // @4619-4620 NewActor(Recog, Param, tag, Series, lParam1, lParam2)
                        actor = NewActor(recog, param, tag, series, l1, l2);
                    actor.CurrentEvent = t1;                             // @4621
                    // 台湾 ClMain.pas@4622-4627：`actor.SendMsg(SM_DIGUP, x, y, dir+light, lParam1, lParam2)`
                    // —— 不是直接落坐标，而是入队，由 ReadyAction 落地、CalcActorFrame 的 SM_DIGUP 分支
                    // 用 `pm.ActDeath` 的帧序列播「从地下钻出」（AxeMon.pas@295-308，TSkeletonOma 系；
                    // Race = 23 时不带 Dir 偏移，54/55 走 else 分支带 Dir 偏移）。
                    // 本地原来直接 Action=0 + 改坐标，出土动画整段被跳过 —— 召唤神兽看起来就是「凭空出现」。
                    int dpx = param, dpy = tag, ddir = Lobyte(series), dlight = Hibyte(series);
                    int pident = m.Ident;
                    actor.SendMsg(pident, a2 =>
                    {
                        a2.X = dpx;
                        a2.Y = dpy;
                        a2.Dir = ddir;
                        a2.ChrLight = dlight;
                        a2.BackStep = false;
                        a2.NormMove = false;
                        a2.RushKung = false;
                        a2.Action = 12;                 // 出土：本地动作下标，帧表取 pm[MDeath]
                        a2.ActFrame = 0;
                        a2.ActTick = Environment.TickCount;
                        a2.LastTick = Environment.TickCount;
                    });
                    return true;
                }

            // ---------- @4629 SM_DIGDOWN ----------
            case MsgId.SM_DIGDOWN:
                {
                    actor = FindActor(recog);
                    if (actor != null)
                    {
                        int ddx = param, ddy = tag;
                        actor.SendMsg(m.Ident, a2 => { a2.X = ddx; a2.Y = ddy; a2.Action = 0; a2.ActTick = Environment.TickCount; });
                    }
                    return true;
                }

            // ---------- @4633 SM_SHOWEVENT ----------
            case MsgId.SM_SHOWEVENT:
                {
                    byte[] smsg = DecodeBuffer(body, 4);
                    int evIdent = smsg.Length >= 4 ? RecordCodec.U16(smsg, 0) : 0;
                    // @4636-4639 TClEvent(Recog, Loword(Tag){x}, Series{y}, Param{事件类型}) + Dir := 0 + EventParam := smsg.Ident
                    AddMapEvent(recog, Loword(tag), series, param, evIdent);
                    return true;
                }

            // ---------- @4641 SM_HIDEEVENT ----------
            case MsgId.SM_HIDEEVENT:
                DelMapEvent(recog);                                      // @4643 EventMan.DelEventById(Recog)
                return true;

            // ---------- @4647 SM_ADDITEM ----------
            case MsgId.SM_ADDITEM:
                _ui?.ClientGetAddItem(body);
                return true;

            // ---------- @4651 SM_BAGITEMS ----------
            case MsgId.SM_BAGITEMS:
                _ui?.ClientGetBagItmes(body);
                return true;

            // ---------- @4655 SM_UPDATEITEM ----------
            case MsgId.SM_UPDATEITEM:
                _ui?.ClientGetUpdateItem(body);
                return true;

            // ---------- @4659 SM_DELITEM ----------
            case MsgId.SM_DELITEM:
                _ui?.ClientGetDelItem(body);
                return true;

            // ---------- @4663 SM_DELITEMS ----------
            case MsgId.SM_DELITEMS:
                _ui?.ClientGetDelItems(body);
                return true;

            // ---------- @4668 SM_DROPITEM_SUCCESS ----------
            case MsgId.SM_DROPITEM_SUCCESS:
                DelDropItem(EdCode.DecodeStringData(body), recog);           // @4670
                return true;

            // ---------- @4672 SM_DROPITEM_FAIL ----------
            case MsgId.SM_DROPITEM_FAIL:
                ClientGetDropItemFail(EdCode.DecodeStringData(body), recog);  // @4674
                return true;

            // ---------- @4677 SM_ITEMSHOW ----------
            case MsgId.SM_ITEMSHOW:
                // @4679 ClientGetShowItem(Recog, Param{x}, Tag{y}, Series{looks}, DecodeString(body))
                AddGroundItem(recog, param, tag, series, EdCode.DecodeStringItemName(body));
                return true;

            // ---------- @4681 SM_ITEMHIDE ----------
            case MsgId.SM_ITEMHIDE:
                DelGroundItem(recog);                                    // @4683
                return true;

            // ---------- @4686 SM_OPENDOOR_OK ----------
            case MsgId.SM_OPENDOOR_OK:
                _map?.OpenDoor(param, tag);                              // @4688
                return true;

            // ---------- @4692 SM_OPENDOOR_LOCK ----------
            case MsgId.SM_OPENDOOR_LOCK:
                AddSysMsg("门被锁住了。");                                // @4694
                return true;

            // ---------- @4696 SM_CLOSEDOOR ----------
            case MsgId.SM_CLOSEDOOR:
                _map?.CloseDoor(param, tag);                             // @4698
                return true;

            // ---------- @4701 SM_TAKEON_OK ----------
            case MsgId.SM_TAKEON_OK:
                _ui?.TakeOnOk(recog);                      // @4703 Myself.Feature := msg.Recog + FeatureChanged
                return true;

            // ---------- @4710 SM_TAKEON_FAIL ----------
            case MsgId.SM_TAKEON_FAIL:
                _ui?.TakeOnFail();                          // @4712-4713
                return true;

            // ---------- @4715 SM_TAKEOFF_OK ----------
            case MsgId.SM_TAKEOFF_OK:
                _ui?.TakeOffOk(recog);                      // @4717
                return true;

            // ---------- @4721 SM_TAKEOFF_FAIL ----------
            case MsgId.SM_TAKEOFF_FAIL:
                _ui?.TakeOffFail();                         // @4723-4727
                return true;

            // ---------- @4729 SM_EXCHGTAKEON_OK / @4730 FAIL（台湾两个分支都是空实现 `;`）----------
            case MsgId.SM_EXCHGTAKEON_OK:
            case MsgId.SM_EXCHGTAKEON_FAIL:
                return true;

            // ---------- @4732 SM_SENDUSEITEMS ----------
            case MsgId.SM_SENDUSEITEMS:
                // 诊断日志：同一账号换角色时，服务端是否真的把 13 个装备格重发了一遍。
                // 没有这行 = 服务端没发（client 无法自行纠正）；有这行但界面仍旧 = 解析/赋值问题。
                Log($"[Equip] SM_SENDUSEITEMS 到达 body={body.Length}B");
                _ui?.ClientGetSenduseItems(body);            // @4734
                return true;

            // ---------- @4736 SM_WEIGHTCHANGED ----------
            case MsgId.SM_WEIGHTCHANGED:
                _ui?.WeightChanged(recog, param, tag, series);  // @4738 校验和 + 三档重量
                return true;

            // ---------- @4755 SM_GOLDCHANGED ----------
            case MsgId.SM_GOLDCHANGED:
                {
                    // @4757 SoundUtil.PlaySound(s_money)
                    Snd(SoundSystem.s_money);
                    int delta = recog - _me.Gold;
                    if (recog > _me.Gold)                          // @4758-4759
                        AddSysMsg($"{delta} 金币增加.");
                    _me.Gold = recog;                              // @4760
                    Log($"[Game] SM_GOLDCHANGED → {recog}");
                    return true;
                }

            // ---------- @4763 SM_FEATURECHANGED ----------
            case MsgId.SM_FEATURECHANGED:
                {
                    // PlayScene.SendMsg(Ident, Recog, 0,0,0, MakeLong(Param,Tag), 0,0,'')
                    int feature = MakeLong(param, tag);
                    actor = FindActor(recog);
                    if (actor != null) actor.SetFeature(feature);
                    if (recog == _myRecog) { ApplySelfFeature(feature); _ui?.OnEquipmentChanged?.Invoke(); }
                    return true;
                }

            // ---------- @4767 SM_CHARSTATUSCHANGED ----------
            case MsgId.SM_CHARSTATUSCHANGED:
                {
                    // 台湾 ClMain.pas@4769：PlayScene.SendMsg(msg.Ident, Recog, 0, 0, 0,
                    //   MakeLong(msg.Param, msg.Tag){feature参数}, msg.Series{state参数}, ...)
                    // 台湾 PlayScn.pas@2029-2030：
                    //   actor.State := Feature;      // 状态位 = MakeLong(Param,Tag)
                    //   actor.HitSpeed := state;     // 攻速偏移 = Series
                    //   if actor = Myself then ChangeWalkHitValues(...)
                    // ★ 这一支**完全不改外观 Feature**。
                    // 本地此前写成 `SetFeature(MakeLong(param,tag))` + `Status = series`，
                    // 把状态位（隐身/麻痹/护体…）当成外观位写进 Feature，
                    // 于是道士一放隐身术（服务端下发状态变化）人物外观就被改掉 —— 实机现象。
                    int stateVal = MakeLong(param, tag);                 // feature 参数 = 状态位
                    Log($"[Game] SM_CHARSTATUSCHANGED recog={recog} status=0x{stateVal:X8} hitspeed={series}");
                    actor = FindActor(recog);
                    if (actor != null)
                    {
                        actor.Status = stateVal;                          // @2029 actor.State := Feature
                        // 同上：Actor.pas@1082 —— State 带 STATE_OPENHEATH($00000002) 就点亮头顶血条
                        if ((stateVal & 0x00000002) != 0) actor.BoOpenHealth = true;
                    }
                    if (recog == _myRecog)
                    {
                        if (_player != null) _player.Status = stateVal;
                        _me.HitSpeed = series;                            // @2030 actor.HitSpeed := state
                        // @2031-2038 的 ChangeWalkHitValues 在本地等价于 CanNextHit 每帧现算
                        // （Game1.cs@1219-1226 直接读 _me.HitSpeed/_me.负重），无需另存走速。
                    }
                    return true;
                }

            // ---------- @4771 SM_CLEAROBJECTS ----------
            case MsgId.SM_CLEAROBJECTS:
                _mapMoving = true;                              // @4773 MapMoving := TRUE
                _clearObjectsT0 = Environment.TickCount64;
                _movingBuffer.Clear();                          // 新一轮切图开始，丢掉上一轮的残包
                Log("[Game] SM_CLEAROBJECTS → MapMoving，后续消息等 SM_CHANGEMAP");
                return true;

            // ---------- @4777 SM_EAT_OK ----------
            case MsgId.SM_EAT_OK:
                _ui?.EatOk();                                   // @4779-4780
                return true;

            // ---------- @4782 SM_EAT_FAIL ----------
            case MsgId.SM_EAT_FAIL:
                _ui?.EatFail();                                 // @4784-4785
                return true;

            // ---------- @4788 SM_ADDMAGIC ----------
            case MsgId.SM_ADDMAGIC:
                if (body.Length != 0) _ui?.ClientGetAddMagic(body);   // @4790
                return true;

            // ---------- @4793 SM_SENDMYMAGIC ----------
            case MsgId.SM_SENDMYMAGIC:
                _ui?.ClientGetMyMagics(recog, body);            // @4795
                return true;

            // ---------- @4798 SM_DELMAGIC ----------
            case MsgId.SM_DELMAGIC:
                _ui?.ClientGetDelMagic(recog);                  // @4800
                return true;

            // ---------- @4802 SM_MAGIC_LVEXP ----------
            case MsgId.SM_MAGIC_LVEXP:
                _ui?.ClientGetMagicLvExp(recog, param, MakeLong(tag, series));   // @4804
                return true;

            // ---------- @4806 SM_DURACHANGE ----------
            case MsgId.SM_DURACHANGE:
                _ui?.ClientGetDuraChange(param, recog, MakeLong(tag, series));   // @4808
                return true;

            // ---------- @4811 SM_MERCHANTSAY ----------
            case MsgId.SM_MERCHANTSAY:
                // @4813 ClientGetMerchantSay(Recog{merchant}, Param{face}, DecodeString(body))
                // NPC 对话正文来自服务端 Envir 的 GBK 文本（Market_Def 等）。必须显式 936：
                // Auto 的 cp950 优先会把这些 GBK 字节解成错字（Big5 严格解不报错，见 TakeNameTail 的说明）。
                _ui?.ClientGetMerchantSay(recog, param, EdCode.DecodeStringData(body));
                return true;

            // ---------- @4815 SM_MERCHANTDLGCLOSE ----------
            case MsgId.SM_MERCHANTDLGCLOSE:
                _ui?.CloseMDlg();                                // @4817
                return true;

            // ---------- @4819 SM_SENDGOODSLIST ----------
            case MsgId.SM_SENDGOODSLIST:
                // @4821 ClientGetSendGoodsList(Recog, body)（台湾内部自己 DecodeString）
                _ui?.ClientGetSendGoodsList(recog, body);
                return true;

            // ---------- @4823 SM_SENDUSERMAKEDRUGITEMLIST ----------
            case MsgId.SM_SENDUSERMAKEDRUGITEMLIST:
                _ui?.ClientGetSendMakeDrugList(recog, EdCode.DecodeStringData(body));   // @4825
                return true;

            // ---------- @4827 SM_SENDUSERSELL ----------
            case MsgId.SM_SENDUSERSELL:
                _ui?.ClientGetSendUserSell(recog);               // @4829
                return true;

            // ---------- @4831 SM_SENDUSERREPAIR ----------
            case MsgId.SM_SENDUSERREPAIR:
                _ui?.ClientGetSendUserRepair(recog);             // @4833
                return true;

            // ---------- @4835 SM_SENDBUYPRICE ----------
            case MsgId.SM_SENDBUYPRICE:
                _ui?.ClientGetSellPrice(recog);                  // @4837-4840
                return true;

            // ---------- @4843 SM_USERSELLITEM_OK ----------
            case MsgId.SM_USERSELLITEM_OK:
                _ui?.ClientGetUserSellOk(recog);                 // @4845-4848
                return true;

            // ---------- @4850 SM_USERSELLITEM_FAIL ----------
            case MsgId.SM_USERSELLITEM_FAIL:
                _ui?.ClientGetUserSellFail();                    // @4852-4855
                return true;

            // ---------- @4858 SM_SENDREPAIRCOST ----------
            case MsgId.SM_SENDREPAIRCOST:
                _ui?.ClientGetRepairCost(recog);                 // @4860-4863
                return true;

            // ---------- @4866 SM_USERREPAIRITEM_OK ----------
            case MsgId.SM_USERREPAIRITEM_OK:
                _ui?.ClientGetUserRepairOk(recog, param, tag);   // @4868-4875
                return true;

            // ---------- @4877 SM_USERREPAIRITEM_FAIL ----------
            case MsgId.SM_USERREPAIRITEM_FAIL:
                _ui?.ClientGetUserRepairFail();                  // @4879-4882
                return true;

            // ---------- @4884 SM_STORAGE_OK / FULL / FAIL（合并标签）----------
            case MsgId.SM_STORAGE_OK:
            case MsgId.SM_STORAGE_FULL:
            case MsgId.SM_STORAGE_FAIL:
                _ui?.ClientGetStorageResult(m.Ident);            // @4886-4896
                return true;

            // ---------- @4898 SM_SAVEITEMLIST ----------
            case MsgId.SM_SAVEITEMLIST:
                _ui?.ClientGetSaveItemList(recog, body);         // @4900-4901
                return true;

            // ---------- @4902 SM_TAKEBACKSTORAGEITEM_OK / FAIL / FULLBAG（合并标签）----------
            case MsgId.SM_TAKEBACKSTORAGEITEM_OK:
            case MsgId.SM_TAKEBACKSTORAGEITEM_FAIL:
            case MsgId.SM_TAKEBACKSTORAGEITEM_FULLBAG:
                _ui?.ClientGetTakeBackResult(m.Ident, recog);    // @4904-4913
                return true;

            // ---------- @4916 SM_BUYITEM_SUCCESS ----------
            case MsgId.SM_BUYITEM_SUCCESS:
                _ui?.ClientGetBuyItemOk(recog, param, tag);      // @4918-4920
                return true;

            // ---------- @4922 SM_BUYITEM_FAIL ----------
            case MsgId.SM_BUYITEM_FAIL:
                // @4924-4929 Recog: 1 物品被卖出 / 2 没有更多物品可以携带了 / 3 你没有足够的钱来购买物品
                switch (recog)
                {
                    case 1: _ui?.MessageDlg("物品被卖出。", UiPanel.MB.Ok); break;
                    case 2: _ui?.MessageDlg("没有更多物品可以携带了。", UiPanel.MB.Ok); break;
                    case 3: _ui?.MessageDlg("你没有足够的钱来购买物品。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"购买失败（{recog}）。"); break;
                }
                return true;

            // ---------- @4931 SM_MAKEDRUG_SUCCESS ----------
            case MsgId.SM_MAKEDRUG_SUCCESS:
                _me.Gold = recog;                                // @4933
                _ui?.MessageDlg("物品已经被正确打造。", UiPanel.MB.Ok);   // @4934
                return true;

            // ---------- @4937 SM_MAKEDRUG_FAIL ----------
            case MsgId.SM_MAKEDRUG_FAIL:
                switch (recog)                                   // @4939-4944
                {
                    case 1: _ui?.MessageDlg("发生了错误", UiPanel.MB.Ok); break;
                    case 2: _ui?.MessageDlg("没有更多物品可以携带了", UiPanel.MB.Ok); break;
                    case 3: _ui?.MessageDlg("金币不足.", UiPanel.MB.Ok); break;
                    case 4: _ui?.MessageDlg("你缺乏所必需的物品。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"打造失败（{recog}）。"); break;
                }
                return true;

            // ---------- @4948 SM_SENDDETAILGOODSLIST ----------
            case MsgId.SM_SENDDETAILGOODSLIST:
                _ui?.ClientGetSendDetailGoodsList(recog, param, tag, body);   // @4950-4951
                return true;

            // ---------- @4953 SM_TEST ----------
            case MsgId.SM_TEST:
                _testReceiveCount++;                             // @4955 Inc(TestReceiveCount)
                Log($"[Game] SM_TEST #{_testReceiveCount}");
                return true;

            // ---------- @4963 SM_GROUPMODECHANGED ----------
            case MsgId.SM_GROUPMODECHANGED:
                _allowGroup = param > 0;                         // @4965 AllowGroup := msg.Param > 0
                _changeGroupModeTime = Environment.TickCount;    // @4966
                return true;

            // ---------- @4969 SM_CREATEGROUP_OK ----------
            case MsgId.SM_CREATEGROUP_OK:
                _allowGroup = true;                              // @4971
                _player.BoOpenHealth = true;                     // @4972 MySelf.BoOpenHealth := TRUE
                _changeGroupModeTime = Environment.TickCount;
                return true;

            // ---------- @4978 SM_CREATEGROUP_FAIL ----------
            case MsgId.SM_CREATEGROUP_FAIL:
                switch (recog)                                   // @4980-4985
                {
                    case -1: _ui?.MessageDlg("已经加入编组。", UiPanel.MB.Ok); break;
                    case -2: _ui?.MessageDlg("这个被加进编组的名字是不正确的。", UiPanel.MB.Ok); break;
                    case -3: _ui?.MessageDlg("你想邀请加入编组的这个用户已经是其他组的成员了。", UiPanel.MB.Ok); break;
                    case -4: _ui?.MessageDlg("对方不允许编组。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"创建编组失败（{recog}）。"); break;
                }
                _changeGroupModeTime = Environment.TickCount;
                return true;

            // ---------- @4988 SM_GROUPADDMEM_OK ----------
            case MsgId.SM_GROUPADDMEM_OK:
                _changeGroupModeTime = Environment.TickCount;   // @4990-4991
                return true;

            // ---------- @4993 SM_GROUPADDMEM_FAIL ----------
            case MsgId.SM_GROUPADDMEM_FAIL:
                switch (recog)                                   // @4995-5002
                {
                    case -1: _ui?.MessageDlg("编组还未成立或者你还不够等级创建。", UiPanel.MB.Ok); break;
                    case -2: _ui?.MessageDlg("这个被加进编组的名字是不正确的。", UiPanel.MB.Ok); break;
                    case -3: _ui?.MessageDlg("已经加入编组。", UiPanel.MB.Ok); break;
                    case -4: _ui?.MessageDlg("对方不允许编组。", UiPanel.MB.Ok); break;
                    case -5: _ui?.MessageDlg("成员上限已经达到。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"加入编组成员失败（{recog}）。"); break;
                }
                _changeGroupModeTime = Environment.TickCount;
                return true;

            // ---------- @5004 SM_GROUPDELMEM_OK ----------
            case MsgId.SM_GROUPDELMEM_OK:
                _changeGroupModeTime = Environment.TickCount;   // @5006-5007
                return true;

            // ---------- @5015 SM_GROUPDELMEM_FAIL ----------
            case MsgId.SM_GROUPDELMEM_FAIL:
                switch (recog)                                   // @5017-5022
                {
                    case -1: _ui?.MessageDlg("编组还未成立或者你还不够等级创建。", UiPanel.MB.Ok); break;
                    case -2: _ui?.MessageDlg("这个被加进编组的名字是不正确的。", UiPanel.MB.Ok); break;
                    case -3: _ui?.MessageDlg("你仍旧不在编组中。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"删除编组成员失败（{recog}）。"); break;
                }
                _changeGroupModeTime = Environment.TickCount;
                return true;

            // ---------- @5024 SM_GROUPCANCEL ----------
            case MsgId.SM_GROUPCANCEL:
                _player.BoOpenHealth = false;                    // @5026 MySelf.BoOpenHealth := FALSE
                ClearGroupMembers();                             // @5027 GroupMembers.Clear
                return true;

            // ---------- @5030 SM_GROUPMEMBERS ----------
            case MsgId.SM_GROUPMEMBERS:
                _player.BoOpenHealth = true;                     // @5032
                _ui?.ClientGetGroupMembers(EdCode.DecodeStringData(body));   // @5033
                return true;

            // ---------- @5037 SM_OPENGUILDDLG ----------
            case MsgId.SM_OPENGUILDDLG:
                _queryMsgTime = Environment.TickCount;           // @5039
                _ui?.ClientGetOpenGuildDlg(EdCode.DecodeStringData(body));   // @5040
                return true;

            // ---------- @5043 SM_SENDGUILDMEMBERLIST ----------
            case MsgId.SM_SENDGUILDMEMBERLIST:
                _queryMsgTime = Environment.TickCount;           // @5045
                _ui?.ClientGetSendGuildMemberList(EdCode.DecodeStringData(body));   // @5046
                return true;

            // ---------- @5049 SM_OPENGUILDDLG_FAIL ----------
            case MsgId.SM_OPENGUILDDLG_FAIL:
                _queryMsgTime = Environment.TickCount;           // @5051
                _ui?.MessageDlg("你仍旧没有加入行会。", UiPanel.MB.Ok);   // @5052
                return true;

            // ---------- @5055 SM_DEALTRY_FAIL ----------
            case MsgId.SM_DEALTRY_FAIL:
                _queryMsgTime = Environment.TickCount;           // @5057
                _ui?.MessageDlg("交易被取消。\\要正确交易你必须和对方面对面。", UiPanel.MB.Ok);   // @5058
                return true;

            // ---------- @5060 SM_DEALMENU ----------
            case MsgId.SM_DEALMENU:
                _queryMsgTime = Environment.TickCount;           // @5062
                _dealWho = EdCode.DecodeStringData(body);            // @5063 DealWho := DecodeString(body)
                // 台湾 DealWho 是 TFrmMain 的字段，交易窗 @5139-5156 直接读它画对方名字；
                // 本地 DealWho 在 UiPanel 里，必须显式搬过去，否则远端窗名字位恒为空。
                if (_ui != null) _ui.DealWho = _dealWho;
                _ui?.OpenDealDlg();                              // @5064
                return true;

            // ---------- @5066 SM_DEALCANCEL ----------
            case MsgId.SM_DEALCANCEL:
                _ui?.DealCancel();                               // @5068-5078（把手上/交易格物品退回背包、退金币、关窗）
                return true;

            // ---------- @5080 SM_DEALADDITEM_OK ----------
            case MsgId.SM_DEALADDITEM_OK:
                _ui?.DealAddItemOk();                            // @5082-5086
                return true;

            // ---------- @5088 SM_DEALADDITEM_FAIL ----------
            case MsgId.SM_DEALADDITEM_FAIL:
                _ui?.DealAddItemFail();                          // @5090-5094
                return true;

            // ---------- @5096 SM_DEALDELITEM_OK ----------
            case MsgId.SM_DEALDELITEM_OK:
                _ui?.DealDelItemOk();                            // @5098-5102（只清 DealDlgItem，不回包）
                return true;

            // ---------- @5104 SM_DEALDELITEM_FAIL ----------
            case MsgId.SM_DEALDELITEM_FAIL:
                _ui?.DealDelItemFail();                          // @5106-5115
                return true;

            // ---------- @5117 SM_DEALREMOTEADDITEM ----------
            case MsgId.SM_DEALREMOTEADDITEM:
                _ui?.ClientGetDealRemoteAddItem(EdCode.DecodeStringData(body));   // @5119
                Snd(SoundSystem.s_deal_additem);                                  // @5120
                return true;

            // ---------- @5122 SM_DEALREMOTEDELITEM ----------
            case MsgId.SM_DEALREMOTEDELITEM:
                _ui?.ClientGetDealRemoteDelItem(EdCode.DecodeStringData(body));   // @5124
                Snd(SoundSystem.s_deal_delitem);                                  // @5125
                return true;

            // ---------- @5128 SM_DEALCHGGOLD_OK / @5134 FAIL（原文两分支实现完全相同）----------
            case MsgId.SM_DEALCHGGOLD_OK:
            case MsgId.SM_DEALCHGGOLD_FAIL:
                _dealGold = recog;                               // @5130/5136 DealGold := msg.Recog
                _me.Gold = MakeLong(param, tag);                 // @5131/5137 Myself.Gold := MakeLong(msg.param, msg.tag)
                _ui?.SetDealGold(_dealGold, _me.Gold);           // 同步交易窗上的金币显示
                return true;

            // ---------- @5140 SM_DEALREMOTECHGGOLD ----------
            case MsgId.SM_DEALREMOTECHGGOLD:
                Snd(SoundSystem.s_money);                        // @5143 SoundUtil.PlaySound(s_money)
                _dealRemoteGold = recog;                         // @5142 DealRemoteGold := msg.Recog
                _ui?.SetDealRemoteGold(_dealRemoteGold);         // 交易窗对方金币
                return true;

            // ---------- @5145 SM_DEALSUCCESS ----------
            case MsgId.SM_DEALSUCCESS:
                _ui?.CloseDealDlg();                             // @5147
                return true;

            // ---------- @5150 SM_SENDUSERSTORAGEITEM ----------
            case MsgId.SM_SENDUSERSTORAGEITEM:
                _ui?.ClientGetSendUserStorage(recog);            // @5152
                return true;

            // ---------- @5155 SM_READMINIMAP_OK ----------
            case MsgId.SM_READMINIMAP_OK:
                _queryMsgTime = Environment.TickCount;           // @5157 querymsgtime := GetTickCount
                // @5157 是同一个全局 querymsgtime：本地 Game1 与 UiPanel 各有一个同名字段，
                // 必须显式清 UiPanel 那个，否则回包解锁对下一次点击无效。
                _ui?.NotifyQueryMsgReply();
                _ui?.ClientGetReadMiniMap(param);                // @5158
                Log($"[MiniMap] ← SM_READMINIMAP_OK param={param}");
                return true;

            // ---------- @5161 SM_READMINIMAP_FAIL ----------
            case MsgId.SM_READMINIMAP_FAIL:
                _queryMsgTime = Environment.TickCount;           // @5163
                _ui?.NotifyQueryMsgReply();
                AddChatBoardString("没有可用的地图", 0xFFFFFF, 0xFF0000);   // @5164
                Log("[MiniMap] ← SM_READMINIMAP_FAIL（服务端 PEnvir.MiniMap=0，本图无小地图数据）");
                return true;

            // ---------- @5167 SM_CHANGEGUILDNAME ----------
            case MsgId.SM_CHANGEGUILDNAME:
                _ui?.ClientGetChangeGuildName(EdCode.DecodeStringData(body));   // @5169
                return true;

            // ---------- @5172 SM_SENDUSERSTATE ----------
            case MsgId.SM_SENDUSERSTATE:
                _ui?.ClientGetSendUserState(body);               // @5174
                return true;

            // ---------- @5177 SM_GUILDADDMEMBER_OK ----------
            case MsgId.SM_GUILDADDMEMBER_OK:
                _net?.SendClientMessage(MsgId.CM_GUILDMEMBERLIST, 0, 0, 0, 0);   // @5179 SendGuildMemberList
                return true;

            // ---------- @5181 SM_GUILDADDMEMBER_FAIL ----------
            case MsgId.SM_GUILDADDMEMBER_FAIL:
                switch (recog)                                   // @5183-5190
                {
                    case 1: _ui?.MessageDlg("你没有权利使用这个命令。", UiPanel.MB.Ok); break;
                    case 2: _ui?.MessageDlg("想加入进来的成员应该来面对掌门人。", UiPanel.MB.Ok); break;
                    case 3: _ui?.MessageDlg("他已经加入我们的行会。", UiPanel.MB.Ok); break;
                    case 4: _ui?.MessageDlg("已经加入其他行会。", UiPanel.MB.Ok); break;
                    case 5: _ui?.MessageDlg("对方不允许加入行会。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"加入行会成员失败（{recog}）。"); break;
                }
                return true;

            // ---------- @5191 SM_GUILDDELMEMBER_OK ----------
            case MsgId.SM_GUILDDELMEMBER_OK:
                _net?.SendClientMessage(MsgId.CM_GUILDMEMBERLIST, 0, 0, 0, 0);   // @5193 SendGuildMemberList
                return true;

            // ---------- @5195 SM_GUILDDELMEMBER_FAIL ----------
            case MsgId.SM_GUILDDELMEMBER_FAIL:
                switch (recog)                                   // @5197-5203
                {
                    case 1: _ui?.MessageDlg("你没有权利使用这个命令。", UiPanel.MB.Ok); break;
                    case 2: _ui?.MessageDlg("不是我们的行会成员。", UiPanel.MB.Ok); break;
                    case 3: _ui?.MessageDlg("行会掌门人不能撤消他自己。", UiPanel.MB.Ok); break;
                    case 4: _ui?.MessageDlg("不能使用命令。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"删除行会成员失败（{recog}）。"); break;
                }
                return true;

            // ---------- @5205 SM_GUILDRANKUPDATE_FAIL ----------
            case MsgId.SM_GUILDRANKUPDATE_FAIL:
                switch (recog)                                   // @5207-5215
                {
                    case -2: _ui?.MessageDlg("[任命错误] 掌门人位置是空的。", UiPanel.MB.Ok); break;
                    case -3: _ui?.MessageDlg("掌门人的职位是空的。", UiPanel.MB.Ok); break;
                    case -4: _ui?.MessageDlg("一个行会只能有两个掌门人。", UiPanel.MB.Ok); break;
                    case -5: _ui?.MessageDlg("新的行会掌门人已经被传位。", UiPanel.MB.Ok); break;
                    case -6: _ui?.MessageDlg("不能添加成员/删除成员。", UiPanel.MB.Ok); break;
                    case -7: _ui?.MessageDlg("职位重复或者出错。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"行会职位变更失败（{recog}）。"); break;
                }
                return true;

            // ---------- @5217 SM_GUILDMAKEALLY_OK / FAIL ----------
            case MsgId.SM_GUILDMAKEALLY_OK:
                return true;
            case MsgId.SM_GUILDMAKEALLY_FAIL:
                switch (recog)                                   // @5220-5225
                {
                    case -1: _ui?.MessageDlg("你没有权利。", UiPanel.MB.Ok); break;
                    case -2: _ui?.MessageDlg("联盟失败。", UiPanel.MB.Ok); break;
                    case -3: _ui?.MessageDlg("你应该面对你想要结盟的行会掌门人。", UiPanel.MB.Ok); break;
                    case -4: _ui?.MessageDlg("对方行会掌门人不允许结盟。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"行会联盟失败（{recog}）。"); break;
                }
                return true;

            // ---------- @5227 SM_GUILDBREAKALLY_OK / FAIL ----------
            case MsgId.SM_GUILDBREAKALLY_OK:
                return true;
            case MsgId.SM_GUILDBREAKALLY_FAIL:
                switch (recog)                                   // @5230-5235
                {
                    case -1: _ui?.MessageDlg("你没有权利。", UiPanel.MB.Ok); break;
                    case -2: _ui?.MessageDlg("你不在行会联盟中。", UiPanel.MB.Ok); break;
                    case -3: _ui?.MessageDlg("这不是一个现有的行会。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"解除联盟失败（{recog}）。"); break;
                }
                return true;

            // ---------- @5238 SM_BUILDGUILD_OK ----------
            case MsgId.SM_BUILDGUILD_OK:
                _ui?.TouchLastestClickTime();                           // @5240 LastestClickTime := GetTickCount
                _ui?.MessageDlg("行会正确建立。", UiPanel.MB.Ok);      // @5241
                return true;

            // ---------- @5244 SM_BUILDGUILD_FAIL ----------
            case MsgId.SM_BUILDGUILD_FAIL:
                _ui?.TouchLastestClickTime();                           // @5246
                switch (recog)                                   // @5247-5251
                {
                    case -1: _ui?.MessageDlg("已经加入行会。", UiPanel.MB.Ok); break;
                    case -2: _ui?.MessageDlg("缺少创建费用。", UiPanel.MB.Ok); break;
                    case -3: _ui?.MessageDlg("你没有准备好需要的全部物品。", UiPanel.MB.Ok); break;
                    default: AddSysMsg($"创建行会失败（{recog}）。"); break;
                }
                return true;

            // ---------- @5253 SM_MENU_OK ----------
            case MsgId.SM_MENU_OK:
                {
                    _ui?.TouchLastestClickTime();                    // @5255 LastestClickTime := GetTickCount
                    if (body.Length != 0)                            // @5256
                        _ui?.MessageDlg(EdCode.DecodeString(body), UiPanel.MB.Ok);
                    return true;
                }

            // ---------- @5259 SM_DLGMSG ----------
            case MsgId.SM_DLGMSG:
                if (body.Length != 0)                                // @5261
                    _ui?.MessageDlg(EdCode.DecodeString(body), UiPanel.MB.Ok);
                return true;

            // ---------- @5266 SM_DONATE_OK / @5271 SM_DONATE_FAIL（都只刷 LastestClickTime）----------
            case MsgId.SM_DONATE_OK:
            case MsgId.SM_DONATE_FAIL:
                _ui?.TouchLastestClickTime();                    // @5268 / @5273
                return true;

            // ---------- @5276 SM_NEXTTIME_PASSWORD ----------
            case MsgId.SM_NEXTTIME_PASSWORD:
                _boOneTimePassword = true;                       // @5278 BoOneTimePassword := TRUE
                _ui?.SetPasswordChar();                          // @5277 EdChat.PasswordChar := '*'
                return true;

            // ---------- @5283 SM_PLAYDICE ----------
            case MsgId.SM_PLAYDICE:
                {
                    // @5285-5286：body 前 22 字符是 TMessageBodyWL，其后是 EncodeString(结果串)
                    byte[] wl = DecodeBuffer(body, RecordCodec.BODY_WL_SIZE);
                    RecordCodec.DecodeBodyWL(wl, out int l1, out int l2, out int t1, out int t2);
                    string tail = body.Length > RecordCodec.BODY_WL_ENC_LEN
                        ? EdCode.DecodeString(body.Substring(RecordCodec.BODY_WL_ENC_LEN)) : "";
                    _ui?.RunDice(param, l1, l2, t1, t2, tail, recog);   // @5287-5306
                    return true;
                }

            default:
                return false;
        }
    }

    // ---- 供后续分支使用的状态 ----
    private string _mapDescription = "";

    /// <summary>台湾 @4440-4446 ChangeWalkHitValues：走速/受击延迟按等级与总重量重算。</summary>
    private void ApplyAbility(byte[] ab)
    {
        if (ab.Length < RecordCodec.ABILITY_SIZE)
        {
            Log($"[Game] SM_ABILITY body 解出 {ab.Length} 字节，不足 {RecordCodec.ABILITY_SIZE}，按原文不解析");
            return;
        }
        _me.Level = RecordCodec.U8(ab, 0);
        // reserved1 = U8(ab, 1)
        int ac = RecordCodec.U16(ab, 2);
        int mac = RecordCodec.U16(ab, 4);
        int dc = RecordCodec.U16(ab, 6);
        int mc = RecordCodec.U16(ab, 8);
        int sc = RecordCodec.U16(ab, 10);
        int hp = RecordCodec.U16(ab, 12);
        int mp = RecordCodec.U16(ab, 14);
        int maxHp = RecordCodec.U16(ab, 16);
        int maxMp = RecordCodec.U16(ab, 18);
        int expCount = RecordCodec.U8(ab, 20);
        int expMaxCount = RecordCodec.U8(ab, 21);
        uint exp = RecordCodec.U32(ab, 24);
        uint maxExp = RecordCodec.U32(ab, 28);
        int weight = RecordCodec.U16(ab, 32);
        int maxWeight = RecordCodec.U16(ab, 34);
        int wearWeight = RecordCodec.U8(ab, 36);
        int maxWearWeight = RecordCodec.U8(ab, 37);
        int handWeight = RecordCodec.U8(ab, 38);
        int maxHandWeight = RecordCodec.U8(ab, 39);

        _me.AcLow = Lobyte(ac); _me.AcHigh = Hibyte(ac);
        _me.MacLow = Lobyte(mac); _me.MacHigh = Hibyte(mac);
        _me.DcLow = Lobyte(dc); _me.DcHigh = Hibyte(dc);
        _me.McLow = Lobyte(mc); _me.McHigh = Hibyte(mc);
        _me.ScLow = Lobyte(sc); _me.ScHigh = Hibyte(sc);
        _me.Hp = hp;
        _me.Mp = mp;
        _me.MaxHp = maxHp;
        _me.MaxMp = maxMp;
        _me.Exp = exp;
        _me.MaxExp = maxExp;
        _me.Weight = weight;
        _me.MaxWeight = maxWeight;
        _me.WearWeight = wearWeight;
        _me.MaxWearWeight = maxWearWeight;
        _me.HandWeight = handWeight;
        _me.MaxHandWeight = maxHandWeight;

        Log($"[Game] SM_ABILITY Lv{_me.Level} HP{hp}/{maxHp} MP{mp}/{maxMp} AC{ac} DC{dc} Exp{exp}/{maxExp} " +
            $"W{weight}/{maxWeight} Wear{wearWeight}/{maxWearWeight} Hand{handWeight}/{maxHandWeight} " +
            $"ExpCount{expCount}/{expMaxCount}");

        // Actor.pas@1157-1159：struckframetime 按 Abil.Level 算，而 Abil 只对自己更新，
        // 所以这里把等级同步给本人的 HumPlayer（受伤动作帧时长要用它）。
        if (_player != null) _player.Level = _me.Level;
    }

    /// <summary>
    /// 台湾 Myself.Feature := … + Myself.FeatureChanged（ClMain.pas @4703 / PlayScn.pas @1813-1816）：
    /// 服务器下发的 Feature 必须同时落到自己的 HumPlayer（影响身体/头发/武器层）和
    /// PlayerStats（状态窗头像 FState.pas @5332-5345 取 sex := DRESSfeature mod 2、hair := HAIRfeature）。
    /// </summary>
    /// <summary>台湾 Myself 在 ResetGameVariables@2871 被置 nil、SM_LOGON(@4042) 才重建；
    /// 任何一个数据包都可能先于重建到达。统一「没有就先建，并把新对象同步给 UI 面板」——
    /// UiPanel 构造时只存了一份拷贝(@584)，不同步就会一直画启动那个默认对象，
    /// 表现为换角色后名字 / 性别 / HPMP 全是上一个角色的。</summary>
    private PlayerStats EnsureMe()
    {
        if (_me == null) _me = new PlayerStats();
        _ui?.SetMe(_me);
        return _me;
    }

    private void ApplySelfFeature(int feature)
    {
        if (feature == 0) return;
        _player?.ApplyFeature(feature);
        EnsureMe();                                 // 外形（性别/头发）是真实数据，先保证落脚对象
        {
            _me.Feature = feature;
            _me.Hair = FeatureBits.Hair(feature);
            _me.Sex = FeatureBits.Dress(feature) & 1;
        }
    }

    /// <summary>把服务端下发的 Feature/Status 同步到自己的 HumPlayer（@4107 的 Myself 分支）。</summary>
    private void ApplySelfDesc(int feature, int status, int x, int y, int dir)
    {
        if (_player == null) return;
        ApplySelfFeature(feature);
        if (x >= 0 && y >= 0) { _player.GridX = x; _player.GridY = y; }
        _player.Dir = dir;
    }

    // ================= 施法/特效（台湾 PlayScn.pas UseMagicSpell / UseMagicFire / UseNormalEffect）=================

    /// <summary>
    /// 台湾 @4381 <c>UseMagicSpell(Recog{who}, Series{effectnum}, Param{tx}, Tag{y}, Str_ToInt(body,0){magic})</c>。
    /// 本机玩家由 _player 播施法动作；远端 Actor 记到 RemoteActor 上供渲染层取用。
    /// </summary>
    private void UseMagicSpell(int who, int effectNum, int tx, int ty, int magicNum)
    {
        if (who == _myRecog)
        {
            if (_player != null)
            {
                // 台湾 ClMain.pas@2140 `adir := GetFlyDirection (actor.XX, actor.YY, targetx, targety)`
                // —— 施法者先朝向目标格，再播 ActSpell；不转向就会出现「朝别处做施法动作」。
                _player.Dir = GetFlyDirection((int)MathF.Round(_player.GridX),
                                              (int)MathF.Round(_player.GridY), tx, ty) & 7;
                _player.PlayOnce(HumPlayer.ActionKind.Spell);
            }
            _lastMagicEffect = new MagicEffect(effectNum, tx, ty, magicNum, Environment.TickCount);
            return;
        }
        RemoteActor a = FindActor(who);
        if (a == null) return;
        a.Dir = GetFlyDirection(a.X, a.Y, tx, ty) & 7;   // @2140 同一句：远程 actor 也转向目标格
        a.Action = 4;                       // ActionKind.Spell
        a.ActFrame = 0;
        a.ActTick = Environment.TickCount;
        a.TargetX = tx;
        a.TargetY = ty;
        a.MagicNum = magicNum;
        a.MagLight = 2;
        a.WarMode = true;                   // Actor.pas@2726 SM_SPELL 也置 WarMode
        a.WarModeTime = Environment.TickCount;
    }

    /// <summary>
    /// 台湾 @4386 <c>UseMagicFire(Recog, Lobyte(Series){efftype}, Hibyte(Series){effnum}, Param{tx}, Tag{y}, param)</c>。
    /// </summary>
    private void UseMagicFire(int who, int effType, int effNum, int tx, int ty, int param4)
    {
        Log($"[MagicFire] who={who} efftype={effType} effnum={effNum} tx={tx} ty={ty} body={param4}");
        RemoteActor a = FindActor(who);
        if (a != null)
        {
            a.TargetX = tx;
            a.TargetY = ty;
            a.MagicNum = effNum;
            // 台湾 ProcHurryMsg@1283-1290 只填 CurMagic 的 Target/EffectType/EffectNumber/TargX/TargY/Recusion，
            // 不碰 Action / ActFrame / ActTick —— 远端施法者的动作早已由 SM_SPELL 起播，这里一改就是重播。
        }
        // 台湾 UseMagicFire@2152-2166 只做 actor.SendMsg(SM_MAGICFIRE)，而 SM_MAGICFIRE 经
        // ProcHurryMsg@1269-1306 **只填 CurMagic、绝不换动作**（已逐行取证）。所以本人开火时
        // 这里**不能再播一次 ActSpell** —— 否则「点魔法播一次（CM_SPELL）+ 开火又播一次」，
        // 屏幕上就是同一次施法动作播了两遍。本条即道士/法师施法动作重复显示的根因。
        _lastMagicFire = new MagicFire(effType, effNum, tx, ty, param4, Environment.TickCount);

        // 真正的特效绘制挂进 EffectList（台湾 Actor.pas SM_MAGICFIRE → PlayScene.NewMagic@1292-1425）。
        // 之前只把参数塞进 _lastMagicFire、无人读取，所以服务端一发开火消息屏幕上什么都不出现。
        SpawnMagicEff(111, effNum, effType, who, tx, ty, param4);
    }

    /// <summary>台湾 @4396 <c>UseNormalEffect(Series{帧号}, Param{X}, Tag{Y})</c>。</summary>
    private void UseNormalEffect(int effectNum, int x, int y)
    {
        _lastNormalEffect = new NormalEffect(effectNum, x, y, Environment.TickCount);
        // 台湾 ClMain.pas@2179-2198：只有 NE_HEARTPALP 会建 TNormalDrawEffect(Mon14.wil, 410, 6, 120, FALSE)
        SpawnNormalEffect(effectNum, x, y);
    }

    /// <summary>最近一次施法特效（渲染层按 (x,y) 落到地图像素；0 长度 = 无）。</summary>
    public readonly record struct MagicEffect(int EffectNum, int X, int Y, int MagicNum, int Tick);
    public readonly record struct MagicFire(int EffType, int EffNum, int X, int Y, int Param4, int Tick);
    public readonly record struct NormalEffect(int Frame, int X, int Y, int Tick);
    private MagicEffect _lastMagicEffect;
    private MagicFire _lastMagicFire;
    private NormalEffect _lastNormalEffect;

    // ================= 地面物品（台湾 PlayScn 的 TItemOnMap 列表 + SM_ITEMSHOW/ITEMHIDE/DROPITEM）=================

    private sealed class GroundItem
    {
        public int Recog, X, Y, Looks;
        public string Name = "";
        public int FlashTime;       // 台湾 ClMain.pas@5674：pd.FlashTime := GetTickCount - Random(3000)
        public bool BoFlash;        // @5675
        public int FlashStep;       // PlayScn.pas@1218-1219
        public int FlashStepTime;   // @1218-1219
    }

    private readonly List<GroundItem> _groundItems = new();

    // 台湾 ClFunc.pas@~40 全局 `DropItems: TList`（"拖出去但服务端还没确认"的暂存表，
    // 元素 PTClientItem）。@1847 丢出时 AddDropItem，@4670 SM_DROPITEM_SUCCESS 时 DelDropItem，
    // @5652 SM_DROPITEM_FAIL 时 GetDropItem 取回退背包。与地面物品表 _groundItems 是两张表。
    private readonly List<ClientItem> _dropItems = new();

    /// <summary>台湾 ClFunc.pas@250-257 <c>AddDropItem(ci)</c>：`new(pc); pc^ := ci; DropItems.Add(pc);`（值拷贝）。</summary>
    private void AddDropItem(ClientItem ci)
    {
        if (ci == null || ci.S.Empty) return;
        ClientItem copy = ci.Clone();
        _dropItems.Add(copy);
        Log($"[Item] AddDropItem {copy.S.Name} MakeIndex={copy.MakeIndex}");
    }

    /// <summary>台湾 ClFunc.pas@259-270 <c>GetDropItem(iname, MakeIndex)</c>：暂存表里按 Name+MakeIndex 取第一件。</summary>
    private ClientItem GetDropItem(string name, int makeIndex)
    {
        for (int i = 0; i < _dropItems.Count; i++)
            if (_dropItems[i].S.Name == name && _dropItems[i].MakeIndex == makeIndex) return _dropItems[i];
        return null;
    }

    /// <summary>台湾 @4679 <c>ClientGetShowItem(Recog, x, y, looks, name)</c>：地图上出现一件物品。</summary>
    private void AddGroundItem(int recog, int x, int y, int looks, string name)
    {
        for (int i = 0; i < _groundItems.Count; i++)
        {
            if (_groundItems[i].Recog == recog)
            {
                _groundItems[i].X = x;
                _groundItems[i].Y = y;
                _groundItems[i].Looks = looks;
                _groundItems[i].Name = name;
                return;
            }
        }
        _groundItems.Add(new GroundItem
        {
            Recog = recog, X = x, Y = y, Looks = looks, Name = name,
            // 台湾 @5674：pd.FlashTime := GetTickCount - Random(3000)；BoFlash := FALSE
            FlashTime = Environment.TickCount - Random.Shared.Next(3000),
            BoFlash = false,
        });
        Log($"[Item] SM_ITEMSHOW recog={recog} ({x},{y}) looks={looks} name={name} 地面物品数={_groundItems.Count}");
    }

    /// <summary>台湾 @4683 <c>ClientGetHideItem(Recog, x, y)</c>。</summary>
    private void DelGroundItem(int recog)
    {
        for (int i = 0; i < _groundItems.Count; i++)
            if (_groundItems[i].Recog == recog) { _groundItems.RemoveAt(i); Log($"[Item] SM_ITEMHIDE recog={recog} 剩余={_groundItems.Count}"); return; }
    }

    /// <summary>
    /// 台湾 ClMain.pas@4668-4671 <c>SM_DROPITEM_SUCCESS: DelDropItem(DecodeString(body), msg.Recog)</c>；
    /// ClFunc.pas@272-283 <c>DelDropItem(iname, MakeIndex)</c> 只在「拖出暂存表」DropItems 里按 S.Name+MakeIndex
    /// 找第一件 Dispose 后 Delete —— **完全不碰地面物品表**。
    /// 地面物件由 SM_ITEMSHOW（ObjBase.pas@6694 RM_ITEMSHOW 广播）建、SM_ITEMHIDE 删，成对增删。
    /// </summary>
    private void DelDropItem(string name, int makeIndex)
    {
        for (int i = 0; i < _dropItems.Count; i++)
        {
            if (_dropItems[i].S.Name == name && _dropItems[i].MakeIndex == makeIndex)
            {
                _dropItems.RemoveAt(i);
                Log($"[Item] DelDropItem {name} MakeIndex={makeIndex}（从拖出暂存表移除）");
                return;
            }
        }
    }

    /// <summary>
    /// 台湾 ClMain.pas@5648-5657 <c>ClientGetDropItemFail(iname, sindex)</c>：
    ///   `pc := GetDropItem(iname, sindex); if pc &lt;&gt; nil then begin AddItemBag(pc^); DelDropItem(iname, sindex); end;`
    /// 即「物品退回背包，然后从暂存表删掉」——原文**没有任何提示文字**（不要自行补提示）。
    /// </summary>
    private void ClientGetDropItemFail(string name, int makeIndex)
    {
        ClientItem pc = GetDropItem(name, makeIndex);
        if (pc != null)
        {
            // 台湾 ClFunc.pas@47 AddItemBag(cu)：放进 ItemArr 第一个空位
            if (_ui?.Inv != null)
            {
                for (int i = 0; i < Inventory.MAXBAGITEM; i++)
                {
                    ClientItem dst = _ui.Inv.ItemArr[i];
                    if (!dst.S.Empty) continue;
                    dst.S = pc.S.Copy();
                    dst.MakeIndex = pc.MakeIndex;
                    dst.Dura = pc.Dura;
                    dst.DuraMax = pc.DuraMax;
                    break;
                }
            }
            DelDropItem(name, makeIndex);
        }
        Log($"[Item] SM_DROPITEM_FAIL name={name} makeIndex={makeIndex} 退回背包={pc != null}");
    }

    // ================= 地图事件（台湾 EventMan.AddEvent / DelEventById）=================

    private sealed class MapEventDesc
    {
        public int Recog, X, Y, EventType, EventParam, Dir;
        public int StartTick;
    }

    private readonly List<MapEventDesc> _mapEvents = new();

    /// <summary>台湾 @4636-4639 <c>TClEvent.Create(Recog, Loword(Tag){x}, Series{y}, Param{e-type})</c>。</summary>
    private void AddMapEvent(int recog, int x, int y, int eventType, int eventParam)
    {
        DelMapEvent(recog);
        _mapEvents.Add(new MapEventDesc
        {
            Recog = recog, X = x, Y = y, EventType = eventType,
            EventParam = eventParam, Dir = 0, StartTick = Environment.TickCount,
        });
    }

    /// <summary>台湾 @4643 <c>EventMan.DelEventById(Recog)</c>。</summary>
    private void DelMapEvent(int recog)
    {
        for (int i = 0; i < _mapEvents.Count; i++)
            if (_mapEvents[i].Recog == recog) { _mapEvents.RemoveAt(i); return; }
    }

    // ================= 换脸（台湾 AddChangeFace）=================

    private readonly HashSet<int> _changeFacePending = new();

    /// <summary>台湾 @4523 <c>AddChangeFace(RecogId)</c>：把 recog 记进待换脸表，下一次该角色 Turn 时套 Feature/Status。</summary>
    private void AddChangeFace(int recog)
    {
        if (recog != 0) _changeFacePending.Add(recog);
    }

    /// <summary>在 SM_TURN / SM_WALK 处理时调用：若该 actor 有等待中的换脸，就套上并清标记。</summary>
    private void ApplyPendingChangeFace(RemoteActor a)
    {
        if (a == null) return;
        if (a.WaitForRecogId == 0) return;
        if (!_changeFacePending.Contains(a.WaitForRecogId)) return;
        a.SetFeature(a.WaitForFeature);
        a.Status = a.WaitForStatus;
        _changeFacePending.Remove(a.WaitForRecogId);
        a.WaitForRecogId = 0;
    }

    /// <summary>台湾 ClMain.pas@470 LatestStruckTime：SM_STRUCK 里仅「自己且 NameColor=249」时更新（@4501-4502）</summary>
    private long _latestStruckTimeMs;
    private bool _weaponBroken;

    /// <summary>台湾 changegroupmodetime：编组操作回包时间戳（节流 UI 刷新）。</summary>
    private int _changeGroupModeTime;
    /// <summary>台湾 TestReceiveCount（SM_TEST 累加）。</summary>
    private int _testReceiveCount;

    /// <summary>台湾 GroupMembers.Clear —— 成员名单在 UiPanel 侧维护，这里转发。</summary>
    private void ClearGroupMembers()
    {
        _ui?.ClearGroupMembers();
    }
}

