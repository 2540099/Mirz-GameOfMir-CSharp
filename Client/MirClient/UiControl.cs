using System;
using System.Collections.Generic;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MirClient;

/// <summary>点击音类型（台湾 TClickSound @DWinCtl 16）。音频系统未接入，仅保留枚举与触发点。</summary>
public enum UiClickSound { csNone, csStone, csGlass, csNorm }

/// <summary>
/// 控件框架全局状态（台湾 DWinCtl.pas 单元级 var @196-200 + 全局过程 @212-232）。
/// MouseCaptureControl / FocusedControl / ModalDWindow 是全工程单例。
/// </summary>
public static class UiGlobal
{
    public const int WINLEFT = 60;        // @10
    public const int WINTOP = 60;         // @11
    public const int WINRIGHT = 800 - 60; // @12
    public const int BOTTOMEDGE = 600 - 30; // @13

    public static UiControl MouseCaptureControl; // @197
    public static UiControl FocusedControl;      // @198
    public static UiControl ModalDWindow;        // @200

    public static GraphicsDevice Device;
    public static GdiFont Font;
    /// <summary>8pt（11px）第二套字形：台湾 FState.pas @2748 `Font.Size := 8`，状态窗物品提示三行专用。
    /// 未就绪时回落到 Font，避免 NULL 绘制。</summary>
    public static GdiFont Font8;

    // ---------- 昼夜四态（台湾 ClMain.pas @455-456 的单元级全局变量）----------
    /// <summary>
    /// 台湾 ClMain.pas @455-456 `ViewFog: Boolean; DayBright: integer;`（全局）。
    /// DayBright 取值 0..3，语义见 Common\Grobal2.pas @1591
    ///   `QI_DAYTIME = 4;  //SUNRAISE DAY SUNSET NIGHT`
    /// 与 Mir200\ObjNpc.pas @714-724 的 SUNRAISE/DAY/SUNSET/NIGHT 串比较表一一对应：
    ///   0 = SUNRAISE（货寒，日出）、1 = DAY（撤，白天）、
    ///   2 = SUNSET（历翅，日落）、3 = NIGHT（广，夜晚）。
    /// 服务端权威来源 Mir200\FrnEngn.pas @306-318 TFrontEngine.ProcessEtc（按小时归类）。
    /// 初值照 ClMain.pas @917-923：DayBright := 3; ViewFog := TRUE; DarkLevel := 0。
    /// </summary>
    public static int DayBright = 3;   // @917 DayBright := 3; //广
    /// <summary>雾等级，由服务端 SM_DAYCHANGING 的 msg.Tag 下发（台湾 ClMain.pas @4463）。</summary>
    public static int DarkLevel = 0;   // @921 DarkLevel := 0;
    /// <summary>台湾 ClMain.pas @4464-4465：DarkLevel = 0 → ViewFog := FALSE，否则 TRUE。</summary>
    public static bool ViewFog = true; // @920 ViewFog := TRUE;


    /// <summary>@212-215：SetDFocus</summary>
    public static void SetDFocus(UiControl dcon) => FocusedControl = dcon;

    /// <summary>@217-220：ReleaseDFocus</summary>
    public static void ReleaseDFocus() => FocusedControl = null;

    /// <summary>@222-226：SetDCapture（台湾另调 Win32 SetCapture(MainWinHandle)；
    /// MonoGame 鼠标坐标来自 SDL 全局状态，拖出窗口同样收得到，故只需记录捕获控件）</summary>
    public static void SetDCapture(UiControl dcon) => MouseCaptureControl = dcon;

    /// <summary>@228-232：ReleaseDCapture</summary>
    public static void ReleaseDCapture() => MouseCaptureControl = null;
}

public delegate void UiPaintEvent(UiControl sender, SpriteBatch sb);
public delegate void UiMouseEvent(UiControl sender, int x, int y);
public delegate void UiClickEvent(UiControl sender, int x, int y);
public delegate void UiDblClickEvent(UiControl sender);
public delegate bool UiInRealAreaEvent(UiControl sender, int x, int y, bool isRealArea);

/// <summary>
/// 台湾 TDControl 的 1:1 直译（DWinCtl.pas @31-100, 实现 @236-640）。
///
/// 坐标语义（务必按台湾原文理解）：
///   · 控件 Left/Top 是**相对 DParent**（逻辑父，不是 VCL Parent）
///   · 鼠标方法收到的 (x,y) 是"本控件的父坐标系"坐标；分发给孩子时传 (x-Left, y-Top)
///   · 绘制坐标用 SurfaceX(Left)/SurfaceY(Top) = 自身 Left 逐级累加所有祖先 Left
/// </summary>
public class UiControl
{
    // ---------- 台湾 TDControl 公有字段 @49-55 ----------
    /// <summary>@242 默认 FALSE。Background=TRUE 的控件不响应自身命中，只转发孩子（全工程仅 DBackground，FState.pas @700）</summary>
    public bool Background;
    public readonly List<UiControl> DControls = new(); // 台湾 DControls: TList
    public WilLibrary WLib;                            // 台湾 WLib: TWMImages
    public int FaceIndex;                              // 台湾 FaceIndex
    public bool WantReturn;                            // @55：Background 控件里由 OnBackgroundClick 置 TRUE 才吞掉点击

    // ---------- VCL TCustomControl 几何 / 可见性 ----------
    public int Left;
    public int Top;
    public int Width = 80;          // @254
    public int Height = 24;         // @255
    public bool Visible = true;     // @240 inherited Visible:=FALSE，@257 FVisible:=TRUE（最终 TRUE）
    public bool EnableFocus;        // @241 默认 FALSE（TDButton.Create @651 置 TRUE）
    public string Caption = "";     // @256
    public UiControl DParent;       // @239 FDParent := nil
    public object Tag;

    // ---------- 事件（published @80-99）----------
    public UiPaintEvent OnDirectPaint;
    public UiMouseEvent OnMouseMove;
    public UiMouseEvent OnMouseDown;
    public UiMouseEvent OnMouseUp;
    public UiClickEvent OnClick;
    public UiInRealAreaEvent OnInRealArea;     // @26：异形命中回调
    public Action<UiControl> OnBackgroundClick; // @45：Background 控件被点时的回调（全工程未赋值）
    public UiDblClickEvent OnDblClick;

    public UiControl() { }

    // ================= 坐标换算 =================

    /// <summary>@326-337：自身 x 加上所有祖先 Left（绘制用）</summary>
    public int SurfaceX(int x)
    {
        UiControl d = this;
        while (true)
        {
            if (d.DParent == null) break;
            x += d.DParent.Left;
            d = d.DParent;
        }
        return x;
    }

    /// <summary>@339-350</summary>
    public int SurfaceY(int y)
    {
        UiControl d = this;
        while (true)
        {
            if (d.DParent == null) break;
            y += d.DParent.Top;
            d = d.DParent;
        }
        return y;
    }

    /// <summary>@353-364：屏幕坐标 → 本控件父坐标系（减所有祖先 Left）</summary>
    public int LocalX(int x)
    {
        UiControl d = this;
        while (true)
        {
            if (d.DParent == null) break;
            x -= d.DParent.Left;
            d = d.DParent;
        }
        return x;
    }

    /// <summary>@366-377</summary>
    public int LocalY(int y)
    {
        UiControl d = this;
        while (true)
        {
            if (d.DParent == null) break;
            y -= d.DParent.Top;
            d = d.DParent;
        }
        return y;
    }

    // ================= 树结构 =================

    /// <summary>@379-382：AddChild 追加到末尾（末尾 = 最后绘制）</summary>
    public void AddChild(UiControl dcon)
    {
        DControls.Add(dcon);
        dcon.DParent = this;
    }

    /// <summary>@384-398：仅 Floating 的 TDWindow 会被移到末尾（台湾原文如此；
    /// 注意"移到末尾=最后绘制"却又是命中分发的最先，二者方向不同，照原文）</summary>
    public void ChangeChildOrder(UiControl dcon)
    {
        if (dcon is not UiWindow) return;
        if (!((UiWindow)dcon).Floating) return;
        for (int i = 0; i < DControls.Count; i++)
        {
            if (DControls[i] == dcon)
            {
                DControls.RemoveAt(i);
                break;
            }
        }
        DControls.Add(dcon);
    }

    // ================= 命中 =================

    /// <summary>
    /// @400-419：矩形 → 有 OnInRealArea 交给它裁 → 否则按 WLib 图片**像素**判透明
    /// （台湾 `if d.Pixels[x-Left, y-Top] <= 0 then inrange := FALSE`，调色板索引 0 = 透明）。
    /// </summary>
    public bool InRange(int x, int y)
    {
        if (x >= Left && x < Left + Width && y >= Top && y < Top + Height)
        {
            bool inrange = true;
            if (OnInRealArea != null)
            {
                inrange = OnInRealArea(this, x - Left, y - Top, inrange);
            }
            else if (WLib != null && FaceIndex >= 0 && FaceIndex < WLib.ImageCount)
            {
                if (!WLib.IsOpaque(FaceIndex, x - Left, y - Top))
                    inrange = false;
            }
            return inrange;
        }
        return false;
    }

    /// <summary>@457-463：捕获控件为 nil、或捕获的是自己、或捕获的是自己的直接父时，才允许接收鼠标按下</summary>
    public bool CanFocusMsg()
    {
        return UiGlobal.MouseCaptureControl == null
            || UiGlobal.MouseCaptureControl == this
            || UiGlobal.MouseCaptureControl == DParent;
    }

    // ================= 鼠标分发 =================

    /// <summary>@465-492：逆序分发给可见孩子 → capture 优先 → Background 不响应自身 → InRange</summary>
    public virtual bool MouseMove(int x, int y)
    {
        for (int i = DControls.Count - 1; i >= 0; i--)
        {
            UiControl c = DControls[i];
            if (c.Visible && c.MouseMove(x - Left, y - Top)) return true;
        }

        if (UiGlobal.MouseCaptureControl != null)
        {
            if (UiGlobal.MouseCaptureControl == this)
            {
                OnMouseMove?.Invoke(this, x, y);
                return true;
            }
            return false;
        }

        if (Background) return false;
        if (InRange(x, y))
        {
            OnMouseMove?.Invoke(this, x, y);
            return true;
        }
        return false;
    }

    /// <summary>@494-523：逆序孩子 → Background 分支（Result 保持 FALSE，事件继续上传）→ CanFocusMsg + InRange</summary>
    public virtual bool MouseDown(int x, int y)
    {
        for (int i = DControls.Count - 1; i >= 0; i--)
        {
            UiControl c = DControls[i];
            if (c.Visible && c.MouseDown(x - Left, y - Top)) return true;
        }

        if (Background)
        {
            if (OnBackgroundClick != null)
            {
                WantReturn = false;
                OnBackgroundClick(this);
                if (WantReturn) return true;
            }
            UiGlobal.ReleaseDFocus();
            return false;   // 台湾 exit，Result 未置 TRUE
        }

        if (CanFocusMsg())
        {
            if (InRange(x, y) || UiGlobal.MouseCaptureControl == this)
            {
                OnMouseDown?.Invoke(this, x, y);
                if (EnableFocus) UiGlobal.SetDFocus(this);
                return true;
            }
        }
        return false;
    }

    /// <summary>@525-552：结构与 MouseMove 同</summary>
    public virtual bool MouseUp(int x, int y)
    {
        for (int i = DControls.Count - 1; i >= 0; i--)
        {
            UiControl c = DControls[i];
            if (c.Visible && c.MouseUp(x - Left, y - Top)) return true;
        }

        if (UiGlobal.MouseCaptureControl != null)
        {
            if (UiGlobal.MouseCaptureControl == this)
            {
                OnMouseUp?.Invoke(this, x, y);
                return true;
            }
            return false;
        }

        if (Background) return false;
        if (InRange(x, y))
        {
            OnMouseUp?.Invoke(this, x, y);
            return true;
        }
        return false;
    }

    /// <summary>@554-579：capture 检查在**最前**，然后逆序孩子 → Background → InRange</summary>
    public virtual bool DblClick(int x, int y)
    {
        if (UiGlobal.MouseCaptureControl != null)
        {
            if (UiGlobal.MouseCaptureControl == this)
            {
                OnDblClick?.Invoke(this);
                return true;
            }
            return false;
        }

        for (int i = DControls.Count - 1; i >= 0; i--)
        {
            UiControl c = DControls[i];
            if (c.Visible && c.DblClick(x - Left, y - Top)) return true;
        }

        if (Background) return false;
        if (InRange(x, y))
        {
            OnDblClick?.Invoke(this);
            return true;
        }
        return false;
    }

    /// <summary>@581-606：capture 检查在最前 → 逆序孩子 → Background → InRange → OnClick</summary>
    public virtual bool Click(int x, int y)
    {
        if (UiGlobal.MouseCaptureControl != null)
        {
            if (UiGlobal.MouseCaptureControl == this)
            {
                OnClick?.Invoke(this, x, y);
                return true;
            }
            return false;
        }

        for (int i = DControls.Count - 1; i >= 0; i--)
        {
            UiControl c = DControls[i];
            if (c.Visible && c.Click(x - Left, y - Top)) return true;
        }

        if (Background) return false;
        if (InRange(x, y))
        {
            OnClick?.Invoke(this, x, y);
            return true;
        }
        return false;
    }

    // ================= 绘制 =================

    /// <summary>
    /// @608-622：绑定图集 + 帧号，并用图片尺寸回写控件 Width/Height
    /// （这就是 FState Initialize 里大量"窗口尺寸来自图"的机制来源）
    /// </summary>
    public void SetImgIndex(WilLibrary lib, int index)
    {
        if (lib == null) return;
        if (index < 0 || index >= lib.ImageCount) return;
        WilFrame d = lib.GetFrame(index);
        WLib = lib;
        FaceIndex = index;
        if (d.Width > 0 && d.Height > 0)
        {
            Width = d.Width;
            Height = d.Height;
        }
    }

    /// <summary>
    /// @624-640：有 OnDirectPaint 就全权交给它；否则 WLib.Images[FaceIndex] 透明绘制；
    /// 随后**正序**递归绘制可见孩子。
    /// 注意：基类不感知 Downed，按下态换帧必须由控件的 OnDirectPaint 自己实现。
    /// </summary>
    public virtual void DirectPaint(SpriteBatch sb)
    {
        if (OnDirectPaint != null)
        {
            OnDirectPaint(this, sb);
        }
        else if (WLib != null && FaceIndex >= 0 && FaceIndex < WLib.ImageCount)
        {
            Texture2D t = WLib.GetTexture(UiGlobal.Device, FaceIndex);
            if (t != null)
                sb.Draw(t, new Vector2(SurfaceX(Left), SurfaceY(Top)), Color.White);
        }

        for (int i = 0; i < DControls.Count; i++)
        {
            if (DControls[i].Visible)
                DControls[i].DirectPaint(sb);
        }
    }

    // ================= 便利 =================

    /// <summary>台湾 TDButton.ClickCount 属性（音效类型），基类无此字段，放这里供统一取用。
    /// 台湾由 FState.pas@2241-2250 <c>DLoginNewClickSound</c> 落三个常量；
    /// 各控件的档位不是写死在 .pas 里的，而是 <b>FState.dfm</b>（二进制窗体资源）逐控件配的
    /// <c>ClickCount = csXxx</c> + <c>OnClickSound = DLoginNewClickSound</c>，
    /// 所以 144 个按钮在台湾原版是<b>真的会响</b>的（见底部的档位表）。</summary>
    public static Action<int> OnPlayClickSound;

    public static void PlayClickSound(UiClickSound sound)
    {
        // @2246-2248：case Clicksound of csNorm / csStone / csGlass
        // csNone 在原文的 case 里没有分支 → 静音
        if (OnPlayClickSound == null) return;
        switch (sound)
        {
            case UiClickSound.csNorm:  OnPlayClickSound(SoundSystem.s_norm_button_click);  break; // 103
            case UiClickSound.csStone: OnPlayClickSound(SoundSystem.s_rock_button_click);  break; // 104
            case UiClickSound.csGlass: OnPlayClickSound(SoundSystem.s_glass_button_click); break; // 105
        }
    }
}

/// <summary>
/// 台湾 TDButton 的 1:1 直译（@102-117, 实现 @646-696）。
/// Downed 按下态 + 鼠标捕获 + **松手时仍在范围内才触发 OnClick**。
/// </summary>
public class UiButton : UiControl
{
    public bool Downed;                            // @108
    public UiClickSound ClickSound = UiClickSound.csNone; // @104 FClickSound / published 名 ClickCount @114
    public UiClickEvent OnButtonClick;             // @105 TDButton 私有的 FOnClick（遮蔽 TDControl.FOnClick）
    public UiMouseEvent OnButtonClickSound;        // @106 FOnClickSound（此处用统一触发点代替）

    public UiButton()
    {
        Downed = false;          // @649
        EnableFocus = true;      // @651 FEnableFocus := TRUE
        ClickSound = UiClickSound.csNone; // @652
    }

    /// <summary>@655-664：捕获自己时按是否仍在范围内维护 Downed（拖出取消按下态）。
    /// 台湾此处把 inherited MouseMove 调了两次，照原文保留（第二次用于在 capture 分支下拿到 Result）</summary>
    public override bool MouseMove(int x, int y)
    {
        bool result = base.MouseMove(x, y);
        if (!Background && !result)
        {
            result = base.MouseMove(x, y);
            if (UiGlobal.MouseCaptureControl == this)
                Downed = InRange(x, y);
        }
        return result;
    }

    /// <summary>@666-676：继承命中后，若自身不是 Background 且当前无其他捕获 → Downed=TRUE + 抢捕获</summary>
    public override bool MouseDown(int x, int y)
    {
        if (base.MouseDown(x, y))
        {
            if (!Background && UiGlobal.MouseCaptureControl == null)
            {
                Downed = true;
                UiGlobal.SetDCapture(this);
            }
            return true;
        }
        return false;
    }

    /// <summary>
    /// @678-696：继承成功 → 释放捕获 → 若仍在范围内触发音效 + OnClick（**这是点击真正生效的时机**）
    /// → Downed 无条件清零。继承失败时同样释放捕获并清 Downed。
    /// </summary>
    public override bool MouseUp(int x, int y)
    {
        if (base.MouseUp(x, y))
        {
            UiGlobal.ReleaseDCapture();
            if (!Background)
            {
                if (InRange(x, y))
                {
                    if (OnButtonClickSound != null) OnButtonClickSound(this, x, y);
                    PlayClickSound(ClickSound);
                    OnButtonClick?.Invoke(this, x, y);
                }
            }
            Downed = false;
            return true;
        }
        UiGlobal.ReleaseDCapture();
        Downed = false;
        return false;
    }
}

/// <summary>
/// 台湾 TDWindow 的 1:1 直译（@150-167, 实现 @812-875）。
/// 可拖动（Floating）+ 边界钳制 + Show 时提到子序末尾（最上层）。
/// </summary>
public class UiWindow : UiButton
{
    public bool Floating;      // @152 FFloating
    /// <summary>
    /// 本地新增开关（台湾无此字段）：Floating 在台湾同时承担「可拖动」和「显示/点击时提到同层最上」
    /// 两件事。按用户要求让登录框 / 修改密码框 / 注册账号框固定不动时，只关掉拖动，
    /// 仍保留 Floating 的提层语义（否则子窗被登录框盖住）。默认 true = 台湾原行为。
    /// </summary>
    public bool Movable = true;
    public int SpotX, SpotY;   // @153
    public int DialogResult;   // @157（模态结果，本地暂未用）

    /// <summary>@812-819：设置可见性；Floating 窗口显示时提到父的子序末尾</summary>
    public void SetVisible(bool flag)
    {
        Visible = flag;
        if (Floating)
        {
            if (DParent != null)
                DParent.ChangeChildOrder(this);
        }
    }

    /// <summary>@821-840：Floating 且被捕获时拖动窗口，边界 WINLEFT/WINRIGHT/WINTOP/BOTTOMEDGE 钳制</summary>
    public override bool MouseMove(int x, int y)
    {
        bool result = base.MouseMove(x, y);
        if (result && Floating && Movable && UiGlobal.MouseCaptureControl == this)
        {
            if (SpotX != x || SpotY != y)
            {
                int al = Left + (x - SpotX);
                int at = Top + (y - SpotY);
                if (al + Width < UiGlobal.WINLEFT) al = UiGlobal.WINLEFT - Width;
                if (al > UiGlobal.WINRIGHT) al = UiGlobal.WINRIGHT;
                if (at + Height < UiGlobal.WINTOP) at = UiGlobal.WINTOP - Height;
                if (at + Height > UiGlobal.BOTTOMEDGE) at = UiGlobal.BOTTOMEDGE - Height;
                Left = al;
                Top = at;
                SpotX = x;
                SpotY = y;
            }
        }
        return result;
    }

    /// <summary>@842-853：按下成功 → Floating 提到末尾 + 记录拖动起点</summary>
    public override bool MouseDown(int x, int y)
    {
        bool result = base.MouseDown(x, y);
        if (result)
        {
            if (Floating && DParent != null)
                DParent.ChangeChildOrder(this);
            SpotX = x;
            SpotY = y;
        }
        return result;
    }

    /// <summary>@855-858：TDWindow.MouseUp 仅转发基类</summary>
    public override bool MouseUp(int x, int y) => base.MouseUp(x, y);

    /// <summary>@860-868：Show = 可见 + Floating 提序 + 取焦点</summary>
    public void Show()
    {
        SetVisible(true);
        if (EnableFocus) UiGlobal.SetDFocus(this);
    }

    /// <summary>@870-875：ShowModal = 可见 + 设全局模态窗 + 取焦点</summary>
    public void ShowModal()
    {
        Visible = true;
        UiGlobal.ModalDWindow = this;
        if (EnableFocus) UiGlobal.SetDFocus(this);
    }
}

public delegate void UiGridAction(UiGrid sender, int col, int row);
public delegate void UiGridPaint(UiGrid sender, int col, int row, Rectangle rc, bool selected, SpriteBatch sb);

/// <summary>
/// 台湾 TDGrid 的 1:1 直译（@119-148 声明，实现 @700-797）。
/// 用于背包物品格（DItemGrid 286×162 = 8×5 格，默认 ColWidth=36 RowHeight=32，正好吻合）。
///
/// 与 TDControl 的三个结构性差异（照原文，勿"修正"）：
///   1. 三个鼠标方法**都不调 inherited** —— 不遍历孩子、不判 Background、不看 MouseCaptureControl
///   2. MouseDown 只认左键；MouseUp 的 ReleaseDCapture 在 `if GetColRow` **之外**
///   3. Click 整段被台湾注释掉，恒返回 FALSE
/// </summary>
public class UiGrid : UiControl
{
    // ---------- 台湾私有字段 @121-128 ----------
    public int ColCount = 8;      // @703
    public int RowCount = 5;      // @704
    public int ColWidth = 36;     // @705
    public int RowHeight = 32;    // @706
    public int ViewTopLine;       // @123（台湾声明但实现未使用）
    public Point SelectCell;      // @124
    public Point DownPos;         // @125
    public UiGridAction OnGridSelect;     // @126
    public UiGridAction OnGridMouseMove;  // @127
    public UiGridPaint OnGridPaint;       // @128

    // ---------- 台湾公有字段 @131-132（声明但实现未使用）----------
    public int CX, CY, Col, Row;

    /// <summary>@712-720：先 InRange（**含像素判定**），再按 ColWidth/RowHeight 求格号</summary>
    public bool GetColRow(int x, int y, out int acol, out int arow)
    {
        acol = 0;
        arow = 0;
        if (!InRange(x, y)) return false;
        acol = (x - Left) / ColWidth;
        arow = (y - Top) / RowHeight;
        return true;
    }

    /// <summary>@722-737：命中格子即选中 + 记按下点 + 抢捕获。**不调 inherited**</summary>
    public override bool MouseDown(int x, int y)
    {
        int acol, arow;
        if (GetColRow(x, y, out acol, out arow))
        {
            SelectCell = new Point(acol, arow);
            DownPos = new Point(x, y);
            UiGlobal.SetDCapture(this);
            return true;
        }
        return false;
    }

    /// <summary>@739-751：范围内就返回 TRUE（即便格子算出界），并回调格号</summary>
    public override bool MouseMove(int x, int y)
    {
        if (InRange(x, y))
        {
            int acol, arow;
            if (GetColRow(x, y, out acol, out arow))
            {
                OnGridMouseMove?.Invoke(this, acol, arow);
            }
            return true;
        }
        return false;
    }

    /// <summary>@753-770：松手时格号与按下时一致才算"选中"（拖到别的格松手不触发）。
    /// ReleaseDCapture 在 `if GetColRow` **之外**（原文 @768）</summary>
    public override bool MouseUp(int x, int y)
    {
        int acol, arow;
        if (GetColRow(x, y, out acol, out arow))
        {
            if (SelectCell.X == acol && SelectCell.Y == arow)
            {
                Col = acol;
                Row = arow;
                OnGridSelect?.Invoke(this, acol, arow);
            }
            UiGlobal.ReleaseDCapture();
            return true;
        }
        UiGlobal.ReleaseDCapture();
        return false;
    }

    /// <summary>@772-782：台湾整段注释掉，恒 FALSE（点击不产生任何行为）</summary>
    public override bool Click(int x, int y) => false;

    /// <summary>
    /// @784-797：有 OnGridPaint 才逐格绘制；**不调 inherited**（不画自身图、不画孩子）。
    /// 注意原文 rc 右边界写的是 `Left + j*(ColWidth+1) - 1`（少了 `(j+1)`），
    /// 导致第 0 列宽为 -1、第 1 列宽为 0 —— 台湾原有 bug，照抄保留；
    /// 若将来实机看到格子退化，改 `Left+(j+1)*(ColWidth+1)-1` / `Top+(i+1)*(RowHeight+1)-1` 即可。
    /// </summary>
    public override void DirectPaint(SpriteBatch sb)
    {
        if (OnGridPaint == null) return;
        for (int i = 0; i < RowCount; i++)
        {
            for (int j = 0; j < ColCount; j++)
            {
                int x1 = Left + j * ColWidth;
                int y1 = Top + i * RowHeight;
                int x2 = Left + j * (ColWidth + 1) - 1;
                int y2 = Top + i * (RowHeight + 1) - 1;
                Rectangle rc = new Rectangle(x1, y1, x2 - x1, y2 - y1);
                bool selected = SelectCell.Y == i && SelectCell.X == j;
                OnGridPaint(this, j, i, rc, selected, sb);
            }
        }
    }
}
