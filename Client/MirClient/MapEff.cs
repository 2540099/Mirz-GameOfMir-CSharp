using System;

namespace MirClient
{
    /// <summary>
    /// 台湾 magiceff.pas@172-178 / @780-825 `TMapEffect`：格子上的静态地图动画特效。
    /// 它继承 `TMagicEff`，但既不飞也不跟目标，只在自己的格子里按帧序播一遍。
    ///
    /// 当前唯一调用点是 `Actor.pas@2803-2815`（`THumActor.Run` 里）：
    /// <code>
    /// if CurrentAction = SM_HEAVYHIT then
    ///    if (frame = 5) and (BoDigFragment) then begin
    ///       BoDigFragment := FALSE;
    ///       meff := TMapEffect.Create (8 * Dir, 3, XX, YY);   // 基址 8*方向、3 帧
    ///       meff.ImgLib := FrmMain.WEffectImg;                // Effect.wil
    ///       meff.NextFrameTime := 80;                         // 每帧 80ms
    ///       PlaySound (s_strike_stone);
    ///       PlayScene.EffectList.Add (meff);
    ///       event := EventMan.GetEvent (XX, YY, ET_PILESTONES);
    ///       if event <> nil then event.EventParam := event.EventParam + 1;
    ///    end;
    /// </code>
    /// 即「挖矿 / 割肉时地上冒出的碎石碎片动画」。
    /// </summary>
    public sealed class MapEff
    {
        /// <summary>`EffectBase`：Effect.wil 里的图片基址（挖矿 = `8 * Dir`）。</summary>
        public int EffectBase;
        /// <summary>`curframe`：相对基址的帧号。</summary>
        public int CurFrame;
        /// <summary>`start`：TMagicEff.Create 里恒 0。</summary>
        public int Start;
        /// <summary>`frame`：总帧数（挖矿 = 3）。</summary>
        public int Frame;
        /// <summary>`NextFrameTime`：每帧间隔 ms（构造里默认 30，挖矿处改成 80）。</summary>
        public int NextFrameTime = 30;
        /// <summary>`RepeatCount`：重复次数，0 = 播完即结束。</summary>
        public int RepeatCount;
        /// <summary>`Rx / Ry`：目标格（DrawEff 里 `Rx := TargetX; Ry := TargetY`）。</summary>
        public int Rx, Ry;
        /// <summary>`steptime`：上次推进帧的时刻（本地用游戏自己的毫秒基准 `_totalMs`，不是 Environment.TickCount）。</summary>
        public long StepTime;
        /// <summary>当前帧热点，由绘制时从 wil 帧头取出。</summary>
        public int Px, Py;

        /// <summary>台湾 magiceff.pas@780-792 `constructor TMapEffect.Create (effbase, effframe, x, y)`。</summary>
        public static MapEff Create(int effBase, int effFrame, int x, int y, long nowMs)
        {
            MapEff e = new MapEff();
            // inherited Create (111, effbase, x, y, x, y, mtExplosion, FALSE, 0)
            e.EffectBase = effBase;
            e.CurFrame = 0;                     // start := 0
            e.Start = 0;
            e.Frame = effFrame;                 // @789 frame := effframe
            e.NextFrameTime = 30;               // @790
            e.RepeatCount = 0;                  // @791
            e.Rx = x;                           // @782-788：cx/cy 与 tx/ty 都是 (x, y)
            e.Ry = y;
            e.StepTime = nowMs;
            return e;
        }

        /// <summary>台湾 magiceff.pas@794-809 `TMapEffect.Run`：返回 false 表示该从 EffectList 里移掉。</summary>
        public bool Run(long nowMs)
        {
            if ((ulong)(nowMs - StepTime) > (ulong)NextFrameTime)      // @797 GetTickCount - steptime > longword(NextFrameTime)
            {
                StepTime = nowMs;
                CurFrame++;                                        // @799
                if (CurFrame > Start + Frame - 1)                  // @800
                {
                    CurFrame = Start + Frame - 1;                  // @801 先钉在末帧
                    if (RepeatCount > 0) { RepeatCount--; CurFrame = Start; }   // @802-804 循环
                    else return false;                                          // @805-806 结束
                }
            }
            return true;
        }
    }
}
