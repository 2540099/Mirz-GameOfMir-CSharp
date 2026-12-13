using System;
using Mir200.Common;
using Mir200.Compat;
using static Mir200.Compat.DelphiSys;
using static Mir200.Common.Grobal2;
using static Mir200.Common.HUtil32;

namespace Mir200
{
    /// <summary>
    /// itmunit.pas 的 1:1 移植：装备附加属性（升级/随机鉴定）计算。
    ///
    /// PTUserItem 在 C# 中改为 ref TUserItem（结构体引用传递）。
    /// </summary>
    public class TItemUnit
    {
        public int GetUpgrade(int count, int ran)
        {
            int result = 0;
            for (int i = 0; i < count; i++)
            {
                if (DelphiSys.Random(ran) == 0) result++;
                else break;
            }
            return result;
        }

        private static ushort AddDura(ushort cur, int n)
            => (ushort)_MIN(65000, cur + n);

        // ---- 武器 ----
        public void UpgradeRandomWeapon(ref TUserItem pu)
        {
            int up, n, incp;

            // 破坏属性
            up = GetUpgrade(12, 15);
            if (DelphiSys.Random(15) == 0) pu.Desc[0] = (byte)(1 + up);      // DC

            // 攻击速度
            up = GetUpgrade(12, 15);
            if (DelphiSys.Random(20) == 0)
            {
                incp = (1 + up) / 3;
                if (incp > 0)
                {
                    if (DelphiSys.Random(3) != 0) pu.Desc[6] = (byte)incp;   // 攻击速度 (-)
                    else pu.Desc[6] = (byte)(10 + incp);                     // 攻击速度 (+)
                }
            }

            // 魔法
            up = GetUpgrade(12, 15);
            if (DelphiSys.Random(15) == 0) pu.Desc[1] = (byte)(1 + up);      // MC

            // 道术
            up = GetUpgrade(12, 15);
            if (DelphiSys.Random(15) == 0) pu.Desc[2] = (byte)(1 + up);      // SC

            // 准确
            up = GetUpgrade(12, 15);
            if (DelphiSys.Random(24) == 0) pu.Desc[5] = (byte)(1 + up / 2);

            // 持久
            up = GetUpgrade(12, 12);
            if (DelphiSys.Random(3) < 2)
            {
                n = (1 + up) * 2000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }

            // 幸运
            up = GetUpgrade(12, 15);
            if (DelphiSys.Random(10) == 0) pu.Desc[7] = (byte)(1 + up / 2);
        }

        // ---- 衣服 ----
        public void UpgradeRandomDress(ref TUserItem pu)
        {
            int up, n;

            up = GetUpgrade(6, 15);
            if (DelphiSys.Random(30) == 0) pu.Desc[0] = (byte)(1 + up);      // AC

            up = GetUpgrade(6, 15);
            if (DelphiSys.Random(30) == 0) pu.Desc[1] = (byte)(1 + up);      // MAC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(40) == 0) pu.Desc[2] = (byte)(1 + up);      // DC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(40) == 0) pu.Desc[3] = (byte)(1 + up);      // MC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(40) == 0) pu.Desc[4] = (byte)(1 + up);      // SC

            up = GetUpgrade(6, 10);
            if (DelphiSys.Random(8) < 6)
            {
                n = (1 + up) * 2000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }
        }

        // ---- 项链 ----
        public void UpgradeRandomNecklace(ref TUserItem pu)
        {
            int up, n;

            up = GetUpgrade(6, 30);
            if (DelphiSys.Random(60) == 0) pu.Desc[0] = (byte)(1 + up);      // AC(HIT)

            up = GetUpgrade(6, 30);
            if (DelphiSys.Random(60) == 0) pu.Desc[1] = (byte)(1 + up);      // MAC(SPEED)

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[2] = (byte)(1 + up);      // DC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[3] = (byte)(1 + up);      // MC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[4] = (byte)(1 + up);      // SC

            up = GetUpgrade(6, 12);
            if (DelphiSys.Random(20) < 15)
            {
                n = (1 + up) * 1000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }
        }

        // ---- 手镯 ----
        public void UpgradeRandomBarcelet(ref TUserItem pu)
        {
            int up, n;

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(20) == 0) pu.Desc[0] = (byte)(1 + up);      // AC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(20) == 0) pu.Desc[1] = (byte)(1 + up);      // MAC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[2] = (byte)(1 + up);      // DC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[3] = (byte)(1 + up);      // MC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[4] = (byte)(1 + up);      // SC

            up = GetUpgrade(6, 12);
            if (DelphiSys.Random(20) < 15)
            {
                n = (1 + up) * 1000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }
        }

        // ---- 19 级项链 ----
        public void UpgradeRandomNecklace19(ref TUserItem pu)
        {
            int up, n;

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(40) == 0) pu.Desc[0] = (byte)(1 + up);      // 魔法回避

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(40) == 0) pu.Desc[1] = (byte)(1 + up);      // 敏捷

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[2] = (byte)(1 + up);      // DC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[3] = (byte)(1 + up);      // MC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[4] = (byte)(1 + up);      // SC

            up = GetUpgrade(6, 10);
            if (DelphiSys.Random(4) < 3)
            {
                n = (1 + up) * 1000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }
        }

        // ---- 戒指 ----
        public void UpgradeRandomRings(ref TUserItem pu)
        {
            int up, n;

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[2] = (byte)(1 + up);      // DC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[3] = (byte)(1 + up);      // MC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[4] = (byte)(1 + up);      // SC

            up = GetUpgrade(6, 12);
            if (DelphiSys.Random(4) < 3)
            {
                n = (1 + up) * 1000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }
        }

        // ---- 23 级戒指 ----
        public void UpgradeRandomRings23(ref TUserItem pu)
        {
            int up, n;

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(40) == 0) pu.Desc[0] = (byte)(1 + up);      // 中毒恢复

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(40) == 0) pu.Desc[1] = (byte)(1 + up);      // 中毒回避

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[2] = (byte)(1 + up);      // DC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[3] = (byte)(1 + up);      // MC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[4] = (byte)(1 + up);      // SC

            up = GetUpgrade(6, 12);
            if (DelphiSys.Random(4) < 3)
            {
                n = (1 + up) * 1000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }
        }

        // ---- 头盔 ----
        public void UpgradeRandomHelmet(ref TUserItem pu)
        {
            int up, n;

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(40) == 0) pu.Desc[0] = (byte)(1 + up);      // AC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[1] = (byte)(1 + up);      // MAC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[2] = (byte)(1 + up);      // DC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[3] = (byte)(1 + up);      // MC

            up = GetUpgrade(6, 20);
            if (DelphiSys.Random(30) == 0) pu.Desc[4] = (byte)(1 + up);      // SC

            up = GetUpgrade(6, 12);
            if (DelphiSys.Random(4) < 3)
            {
                n = (1 + up) * 1000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }
        }

        // ---- 随机鉴定：头盔 ----
        public void RandomSetUnknownHelmet(ref TUserItem pu)
        {
            int up, n, sum;

            up = GetUpgrade(4, 3) + GetUpgrade(4, 8) + GetUpgrade(4, 20);
            if (up > 0) pu.Desc[0] = (byte)up;      // AC
            sum = up;

            up = GetUpgrade(4, 3) + GetUpgrade(4, 8) + GetUpgrade(4, 20);
            if (up > 0) pu.Desc[1] = (byte)up;      // MAC
            sum += up;

            up = GetUpgrade(3, 15) + GetUpgrade(3, 30);
            if (up > 0) pu.Desc[2] = (byte)up;      // DC
            sum += up;

            up = GetUpgrade(3, 15) + GetUpgrade(3, 30);
            if (up > 0) pu.Desc[3] = (byte)up;      // MC
            sum += up;

            up = GetUpgrade(3, 15) + GetUpgrade(3, 30);
            if (up > 0) pu.Desc[4] = (byte)up;      // SC
            sum += up;

            up = GetUpgrade(6, 30);
            if (up > 0)
            {
                n = (1 + up) * 1000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }

            if (DelphiSys.Random(30) == 0) pu.Desc[7] = 1;
            pu.Desc[8] = 1;

            if (sum >= 3)
            {
                if (pu.Desc[0] >= 5) { pu.Desc[5] = 1; pu.Desc[6] = (byte)(25 + pu.Desc[0] * 3); return; }
                if (pu.Desc[2] >= 2) { pu.Desc[5] = 1; pu.Desc[6] = (byte)(35 + pu.Desc[2] * 4); return; }
                if (pu.Desc[3] >= 2) { pu.Desc[5] = 2; pu.Desc[6] = (byte)(18 + pu.Desc[3] * 2); return; }
                if (pu.Desc[4] >= 2) { pu.Desc[5] = 3; pu.Desc[6] = (byte)(18 + pu.Desc[4] * 2); return; }
                pu.Desc[6] = (byte)(18 + sum * 2);
            }
        }

        // ---- 随机鉴定：戒指 ----
        public void RandomSetUnknownRing(ref TUserItem pu)
        {
            int up, n, sum;

            up = GetUpgrade(3, 4) + GetUpgrade(3, 8) + GetUpgrade(6, 20);
            if (up > 0) pu.Desc[2] = (byte)up;      // DC
            sum = up;

            up = GetUpgrade(3, 4) + GetUpgrade(3, 8) + GetUpgrade(6, 20);
            if (up > 0) pu.Desc[3] = (byte)up;      // MC
            sum += up;

            up = GetUpgrade(3, 4) + GetUpgrade(3, 8) + GetUpgrade(6, 20);
            if (up > 0) pu.Desc[4] = (byte)up;      // SC
            sum += up;

            up = GetUpgrade(6, 30);
            if (up > 0)
            {
                n = (1 + up) * 1000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }

            if (DelphiSys.Random(30) == 0) pu.Desc[7] = 1;
            pu.Desc[8] = 1;

            if (sum >= 3)
            {
                if (pu.Desc[2] >= 3) { pu.Desc[5] = 1; pu.Desc[6] = (byte)(25 + pu.Desc[2] * 3); return; }
                if (pu.Desc[3] >= 3) { pu.Desc[5] = 2; pu.Desc[6] = (byte)(18 + pu.Desc[3] * 2); return; }
                if (pu.Desc[4] >= 3) { pu.Desc[5] = 3; pu.Desc[6] = (byte)(18 + pu.Desc[4] * 2); return; }
                pu.Desc[6] = (byte)(18 + sum * 2);
            }
        }

        // ---- 随机鉴定：手镯 ----
        public void RandomSetUnknownBracelet(ref TUserItem pu)
        {
            int up, n, sum;

            up = GetUpgrade(3, 5) + GetUpgrade(5, 20);
            if (up > 0) pu.Desc[0] = (byte)up;      // AC
            sum = up;

            up = GetUpgrade(3, 5) + GetUpgrade(5, 20);
            if (up > 0) pu.Desc[1] = (byte)up;      // MAC
            sum += up;

            up = GetUpgrade(3, 15) + GetUpgrade(5, 30);
            if (up > 0) pu.Desc[2] = (byte)up;      // DC
            sum += up;

            up = GetUpgrade(3, 15) + GetUpgrade(5, 30);
            if (up > 0) pu.Desc[3] = (byte)up;      // MC
            sum += up;

            up = GetUpgrade(3, 15) + GetUpgrade(5, 30);
            if (up > 0) pu.Desc[4] = (byte)up;      // SC
            sum += up;

            up = GetUpgrade(6, 30);
            if (up > 0)
            {
                n = (1 + up) * 1000;
                pu.DuraMax = AddDura(pu.DuraMax, n);
                pu.Dura = AddDura(pu.Dura, n);
            }

            if (DelphiSys.Random(30) == 0) pu.Desc[7] = 1;
            pu.Desc[8] = 1;

            if (sum >= 2)
            {
                if (pu.Desc[0] >= 3) { pu.Desc[5] = 1; pu.Desc[6] = (byte)(25 + pu.Desc[0] * 3); return; }
                if (pu.Desc[2] >= 2) { pu.Desc[5] = 1; pu.Desc[6] = (byte)(30 + pu.Desc[2] * 3); return; }
                if (pu.Desc[3] >= 2) { pu.Desc[5] = 2; pu.Desc[6] = (byte)(20 + pu.Desc[3] * 2); return; }
                if (pu.Desc[4] >= 2) { pu.Desc[5] = 3; pu.Desc[6] = (byte)(20 + pu.Desc[4] * 2); return; }
                pu.Desc[6] = (byte)(18 + sum * 2);
            }
        }

        /// <summary>
        /// GetUpgradeStdItem：把 TUserItem 的升级值叠加到 TStdItem 上。
        /// 【事实】Delphi 的 MakeWord(a,b: Byte) 会对实参做 8 位截断，这里用 (byte) 显式表达。
        /// </summary>
        public void GetUpgradeStdItem(TUserItem ui, ref TStdItem std)
        {
            switch (std.StdMode)
            {
                case 5:
                case 6: // 武器
                    std.DC = MakeWord(LoByte(std.DC), (byte)(HiByte(std.DC) + ui.Desc[0]));
                    std.MC = MakeWord(LoByte(std.MC), (byte)(HiByte(std.MC) + ui.Desc[1]));
                    std.SC = MakeWord(LoByte(std.SC), (byte)(HiByte(std.SC) + ui.Desc[2]));
                    std.AC = MakeWord((byte)(LoByte(std.AC) + ui.Desc[3]), (byte)(HiByte(std.AC) + ui.Desc[5]));
                    std.MAC = MakeWord((byte)(LoByte(std.MAC) + ui.Desc[4]), (byte)(HiByte(std.MAC) + ui.Desc[6]));
                    if (ui.Desc[7] >= 1 && ui.Desc[7] <= 10)
                        std.SpecialPwr = (sbyte)ui.Desc[7];
                    if (ui.Desc[10] != 0)
                        std.ItemDesc = (byte)(std.ItemDesc | 0x01);
                    break;

                case 10:
                case 11: // 衣服
                    std.AC = MakeWord(LoByte(std.AC), (byte)(HiByte(std.AC) + ui.Desc[0]));
                    std.MAC = MakeWord(LoByte(std.MAC), (byte)(HiByte(std.MAC) + ui.Desc[1]));
                    std.DC = MakeWord(LoByte(std.DC), (byte)(HiByte(std.DC) + ui.Desc[2]));
                    std.MC = MakeWord(LoByte(std.MC), (byte)(HiByte(std.MC) + ui.Desc[3]));
                    std.SC = MakeWord(LoByte(std.SC), (byte)(HiByte(std.SC) + ui.Desc[4]));
                    break;

                case 15:
                case 19:
                case 20:
                case 21:
                case 22:
                case 23:
                case 24:
                case 26: // 头盔/项链/手镯/戒指
                    std.AC = MakeWord(LoByte(std.AC), (byte)(HiByte(std.AC) + ui.Desc[0]));
                    std.MAC = MakeWord(LoByte(std.MAC), (byte)(HiByte(std.MAC) + ui.Desc[1]));
                    std.DC = MakeWord(LoByte(std.DC), (byte)(HiByte(std.DC) + ui.Desc[2]));
                    std.MC = MakeWord(LoByte(std.MC), (byte)(HiByte(std.MC) + ui.Desc[3]));
                    std.SC = MakeWord(LoByte(std.SC), (byte)(HiByte(std.SC) + ui.Desc[4]));
                    if (ui.Desc[5] > 0) std.Need = ui.Desc[5];
                    if (ui.Desc[6] > 0) std.NeedLevel = ui.Desc[6];
                    break;
            }
        }
    }
}
