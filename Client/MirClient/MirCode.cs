using System;
using System.Text;

namespace MirClient
{
    /// <summary>
    /// 台湾 <c>Common\EDCode.pas</c> 的 1:1 直译。
    /// 6bit 编码：每 6 位压成一个可打印字符（<c>+$3C</c>，即 <c>'&lt;'</c> 起始）。
    /// 用于客户端与 Gate 之间所有文本协议的 payload。
    /// </summary>
    public static class EdCode
    {
        /// <summary>EDCode.pas：MAGIC_BYTE = $3C（60，字符 '&lt;'）。</summary>
        public const byte MAGIC_BYTE = 0x3C;

        /// <summary>EDCode.pas：BUFFERSIZE = 10000（Grobal2.pas@1690）。</summary>
        public const int BUFFERSIZE = 10000;

        /// <summary>
        /// 是否执行 EDCode.pas@59-62 的尾部补位。台湾原版有，实测本服务端也要求有
        /// （无补位时 CM_IDPASSWORD 少 1 字符、恒回 SM_PASSWD_FAIL(-1)），默认开启。
        /// </summary>
        public static bool EncodeTrailingPad = true;

        /// <summary>
        /// EDCode.pas@70-71：<c>Masks: array[2..6] of byte = ($FC, $F8, $F0, $E0, $C0)</c>。
        /// Decode6BitBuf 里 bitpos 只取 2/4/6，故实际用到 Masks[2]=$FC、Masks[4]=$F0、Masks[6]=$C0。
        /// 这里按 Delphi 的下标补成 0..6，直接以 bitpos 取值。
        /// </summary>
        private static readonly byte[] Masks =
        {
            0x00, 0x00,          // [0] [1] 不使用
            0xFC, 0xF8, 0xF0,    // [2] [3] [4]
            0xE0, 0xC0           // [5] [6]
        };

        /// <summary>
        /// EDCode.pas：Encode6BitBuf(SrcBuf, DestBuf, SrcLen, DestLen)。
        /// 逐字节把 8 位流压成 6 位流，每个 6bit 值 +$3C 落成可打印字符。
        /// </summary>
        public static string Encode6BitBuf(byte[] src, int srcLen)
        {
            if (srcLen == 0) return string.Empty;
            StringBuilder dest = new StringBuilder(srcLen * 2);
            // rest / restcount / made / ch 与 Delphi 变量同义
            int rest = 0;
            int restcount = 0;
            for (int i = 0; i < srcLen; i++)
            {
                byte ch = src[i];
                // @26: made := (rest or (ch shr (2 + restcount))) and $3F
                int made = (rest | (ch >> (2 + restcount))) & 0x3F;
                // @: rest := ((ch shl (8 - (2 + restcount))) shr 2) and $3F
                rest = ((ch << (8 - (2 + restcount))) >> 2) & 0x3F;
                restcount += 2;
                if (restcount < 6)
                {
                    // @36-: 只出 1 个字符
                    dest.Append((char)(made + MAGIC_BYTE));
                }
                else
                {
                    // @46-51: 出 2 个字符
                    dest.Append((char)(made + MAGIC_BYTE));
                    dest.Append((char)(rest + MAGIC_BYTE));
                    rest = 0;
                    restcount = 0;
                }
            }
            // 台湾 EDCode.pas@59-62 循环结束后还有一段：
            //   if restcount > 0 then begin dest[destpos] := char(rest + $3C); Inc(destpos); end;
            // 实测：CM_IDPASSWORD 的 body 有补位是 18 字符、服务端认；去掉补位只有 17 字符、服务端判 SM_PASSWD_FAIL(-1)。
            // 所以台湾这段补位是协议必需的，必须保留。
            if (EncodeTrailingPad && restcount > 0)
            {
                dest.Append((char)(rest + MAGIC_BYTE));
            }
            return dest.ToString();
        }

        /// <summary>
        /// EDCode.pas：Decode6BitBuf(Str, Buf, BufLen)，返回解出的字节数组（不含 Delphi 末尾写入的 #0）。
        /// </summary>
        public static byte[] Decode6BitBuf(string str, int maxLen)
        {
            if (string.IsNullOrEmpty(str)) return Array.Empty<byte>();

            byte[] buf = new byte[maxLen];
            int bufpos = 0;
            int bitpos = 2;   // EDCode.pas 初始 bitpos := 2
            int madebit = 0;
            int tmp = 0;

            for (int i = 0; i < str.Length; i++)
            {
                // EDCode.pas@83-88：if Integer(source[i]) - $3C >= 0 then ch := Byte(source[i]) - $3C
                //                    else begin bufpos := 0; break; end;
                int ch = (int)str[i] - MAGIC_BYTE;
                if (ch < 0) { bufpos = 0; break; }
                ch &= 0xFF;

                if (bufpos >= maxLen) break;      // @90

                if (madebit + 6 >= 8)   // @92 攒够一个字节就吐
                {
                    // @93-102
                    byte v = (byte)(tmp | ((ch & 0x3F) >> (6 - bitpos)));
                    buf[bufpos] = v;
                    bufpos++;
                    madebit = 0;
                    if (bitpos < 6) bitpos += 2;
                    else
                    {
                        bitpos = 2;
                        continue;
                    }
                }
                // @104-105：tmp := Byte(Byte(ch shl bitpos) and Masks[bitpos])
                tmp = (byte)(((ch << bitpos) & 0xFF) & Masks[bitpos]);
                madebit += 8 - bitpos;
            }

            if (bufpos == 0) return Array.Empty<byte>();
            byte[] outBuf = new byte[bufpos];
            Array.Copy(buf, outBuf, bufpos);
            return outBuf;
        }

        /// <summary>
        /// EDCode.pas：EncodeMessage(Msg) —— 12 字节 TDefaultMessage → 16 字符。
        /// </summary>
        public static string EncodeMessage(DefaultMessage msg)
        {
            byte[] raw = msg.ToBytes();
            return Encode6BitBuf(raw, raw.Length);
        }

        /// <summary>
        /// EDCode.pas：DecodeMessage(Str) —— 16 字符 → 12 字节 TDefaultMessage。
        /// </summary>
        public static DefaultMessage DecodeMessage(string str)
        {
            byte[] buf = Decode6BitBuf(str, BUFFERSIZE);
            if (buf.Length < DefaultMessage.SIZE)
            {
                // 长度不足时按 Delphi Move 语义补 0
                byte[] pad = new byte[DefaultMessage.SIZE];
                Array.Copy(buf, pad, buf.Length);
                buf = pad;
            }
            return DefaultMessage.FromBytes(buf, 0);
        }

        /// <summary>EDCode.pas：EncodeString(str) —— 把字符串按 ANSI 字节流出 6bit 编码。</summary>
        public static string EncodeString(string str)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            byte[] raw = Ansi.GetBytes(str);
            return Encode6BitBuf(raw, raw.Length);
        }

        /// <summary>EDCode.pas：DecodeString(str) —— 6bit 解码回 ANSI 字符串。</summary>
        public static string DecodeString(string str)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            byte[] raw = Decode6BitBuf(str, BUFFERSIZE);
            return Ansi.GetString(raw);
        }

        /// <summary>
        /// 台湾原版 ACP（cp950）版本的 <see cref="EncodeString"/>。
        /// <para>
        /// 台湾 <c>ClMain.pas</c> 的所有上行都走同一个 ACP（客户端运行在 Big5 系统上），
        /// 服务端把玩家文本原样存/转发，所以「玩家名 + 服务端 Big5 字面量」拼成的消息整串都是 cp950。
        /// 本机服务端的数据文件是 GBK，只有**数据来源**的文本才是 936；玩家自建文本必须按 950 发，
        /// 否则回显就成了「936 字节 <c>C0B2</c> 被 cp950 解成「徽」」这类乱码（实测：13 个「啦」→ 9 个「徽」）。
        /// </para>
        /// </summary>
        public static string EncodeStringTw(string str)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            byte[] raw = Ansi.TwRaw.GetBytes(str);
            return Encode6BitBuf(raw, raw.Length);
        }

        /// <summary>
        /// 同上，但用于**服务端数据文件来源**的文本（公告正文、地图说明、物品/怪物/角色名、玩家发言）。
        /// <para>
        /// 这类内容不是编译进 Delphi 程序里的繁体文案，而是服务端运行时从本机 GBK 的文件/DB 读出来、
        /// 原样透传的字符串；用 cp950 解会大面积非法字节变成 '?'（公告框那种整屏问号就是这么来的），
        /// 必须按 GBK(936) 解。
        /// </para>
        /// </summary>
        public static string DecodeStringData(string str)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            byte[] raw = Decode6BitBuf(str, BUFFERSIZE);
            return Ansi.GetStringData(raw);
        }

        /// <summary>
        /// 下行「渠道不确定」的文本解码（聊天/角色名等混合通道）。
        /// 先按 cp950 严格解（服务端 exe 里的繁体字面量），失败再按 GBK 严格解（运行期数据/玩家发言），
        /// 见 <see cref="Ansi.GetStringAuto"/>。解出来都已转成简体。
        /// </summary>
        public static string DecodeStringAuto(string str)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            byte[] raw = Decode6BitBuf(str, BUFFERSIZE);
            return Ansi.GetStringAuto(raw);
        }

        /// <summary>
        /// 玩家发言类消息（SM_HEAR / SM_CRY / SM_GROUPMESSAGE / SM_GUILDMESSAGE）的专用解码。
        /// <para>
        /// 台湾 <c>ObjBase.pas</c> 把这些广播拼成「名字 + 分隔符 + 正文」：
        /// <c>@2313 Say</c> = <c>UserName + ': ' + saystr</c>、
        /// <c>@11705 GroupMsg</c> = <c>UserName + ': ' + str</c>、
        /// <c>@11711 GuildMsg</c> = <c>UserName + ':' + str</c>、
        /// <c>@11724 CryCry</c> = <c>'(!)' + UserName + ':' + str</c>。
        /// </para>
        /// <para>
        /// 名字来自 DB（本机 GBK），正文来自客户端上行（cp950），两种编码拼在同一条 body 里。
        /// 整串投票会被正文带偏：实测「魔法师」的 GBK 字节被 cp950 解成「蔼杨呇」。
        /// 故按第一个 <c>:</c> 切开，前段（去掉 <c>(!)</c>）走 GBK 名字通道，后段仍走投票。
        /// </para>
        /// </summary>
        public static string DecodeSayAuto(string str)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            byte[] raw = Decode6BitBuf(str, BUFFERSIZE);
            return Ansi.GetSayAuto(raw);
        }

        /// <summary>
        /// SM_ITEMSHOW 的物品名专用解码（台湾 ClMain.pas@4679 ClientGetShowItem 的 name 参数）。
        /// 物品名有两个来源：DB（GBK）与服务端 exe 里的 cp950 繁体字面量（掉落金币 '金幣'，
        /// ObjBase.pas@6742），所以要做双解择优，见 <see cref="Ansi.GetStringDataOrTw"/>。
        /// 此前一律按 GBK 解，金币名 AA F7 B9 F4 解成乱码（实机「地上的金币名字乱码」）。
        /// </summary>
        public static string DecodeStringItemName(string str)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            byte[] raw = Decode6BitBuf(str, BUFFERSIZE);
            return Ansi.GetStringDataOrTw(raw);
        }
    }

    /// <summary>
    /// 编解码用的 ANSI 代码页。
    /// <para>
    /// 这台机器上的服务端是「台湾程序 + 简体配置」的混合体，两个方向不是同一个代码页：
    /// </para>
    /// <list type="bullet">
    /// <item>**下行**（服务端 → 客户端）：服务端源码里硬编码的中文文案是繁体，编译进 Delphi 的
    ///   AnsiString 后是 Big5(cp950)。聊天板的「攻擊模式 / 歡迎來到…」就是这一类，用 936 解会整行乱码。</item>
    /// <item>**上行**（客户端 → 服务端）：服务端不做编码转换，收上去的字节直接拿去和运行时配置做字节比较
    ///   （`LMain.pas@1162 svname := DecodeString(body)` → `GetUserGateAddr(svname,…)`，
    ///   svname 来自 `Mir200\!setup.txt` 的 `ServerName=魔界传奇`，**该文件是 GBK**）。
    ///   用 950 编「魔界传奇」时「传」在 Big5 里没有码位、会变成 '?'，服务端随即查不到网关，
    ///   静默不回包（`if (runaddr <> '') and (runport > 0)` 之外没有 else），表现为「服务器按钮点了没反应」。</item>
    /// </list>
    /// 所以：收 = cp950，发 = gbk(936)。
    /// </summary>
    public static class Ansi
    {
        private static readonly Encoding DownRaw; // 服务端下行原始：繁体 Big5
        private static readonly Encoding Down;    // 下行解码出口：cp950 解完再繁→简（客户端只显示简体）
        private static readonly Encoding Up;      // 客户端上行：服务端配置/存档的 GBK
        private static readonly Encoding? StrictDown; // 950 严格解码（非法字节直接抛），用于下行双解择优
        private static readonly Encoding? StrictUp;   // 936 严格解码（同上）

        static Ansi()
        {
            try
            {
                // .NET (Core) 默认不带非 Unicode 代码页，必须先注册 CodePages provider 才能取 950/936。
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                DownRaw = Encoding.GetEncoding(950);
                Down = new SimplifiedEncoding(DownRaw);
                Up = Encoding.GetEncoding(936);
                StrictDown = Encoding.GetEncoding(950, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
                StrictUp = Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            }
            catch
            {
                DownRaw = Down = Up = Encoding.UTF8;
                StrictDown = StrictUp = null;
            }
        }

        /// <summary>上行编码（发包、协议自检往返用）</summary>
        public static byte[] GetBytes(string s) => Up.GetBytes(s);
        /// <summary>下行解码（服务端程序内硬编码的中文文案，繁体 Big5 → 简体）</summary>
        public static string GetString(byte[] b) => Down.GetString(b);
        /// <summary>台湾原版 ACP（Big5）。玩家自建文本（发言、角色名）按它上行，才能与服务端
        /// 编译进去的 Big5 字面量拼在同一条消息里（如 <c>ObjBase.pas@13937 UserName + '  和您開始交易。'</c>）。</summary>
        public static Encoding TwRaw => DownRaw;
        /// <summary>下行解码（服务端数据文件/DB 里的中文，本机 GBK；同样是简体）</summary>
        public static string GetStringData(byte[] b) => Up.GetString(b);
        /// <summary>同上，但直接从 byte[] 的指定区间解（ShortString 这类「长度字节 + 内容」字段用）。</summary>
        public static string GetStringData(byte[] b, int offset, int count) => Up.GetString(b, offset, count);

        /// <summary>
        /// 服务端「数据名」通道的双解择优：物品名这类既有 DB 里的 GBK 名、
        /// 又有服务端 exe 里硬编码的 cp950 繁体字面量（ObjBase.pas@6742 掉落金币下发 '金幣'）。
        /// <para>
        /// 判据不用区段投票：本通道里 GBK 名 100% 能通过 936 严格解码，
        /// 而 cp950 字面量（实测 金幣 = AA F7 B9 F4）在 936 下必抛非法字节
        /// （AA 不是合法 GBK 首字节），所以「936 严格成功即 GBK、失败才转 950」是精确判据，
        /// 不会像投票那样把「匕首」「银蛇」这类 2 字短名误判成繁体。
        /// </para>
        /// </summary>
        public static string GetStringDataOrTw(byte[] b)
        {
            if (b == null || b.Length == 0) return string.Empty;
            int n = b.Length;
            while (n > 0 && b[n - 1] == 0) n--;
            if (n == 0) return string.Empty;
            byte[] t = n == b.Length ? b : b[..n];

            // 先用宽松 936 解（与历史上正确的 25 种 DB 物品名保持一致）。
            string g = Up.GetString(t);
            if (IsPlainGbName(g, t)) return g;

            // 「解出的字数 < 原始双字节对数」= 936 丢弃了字节（实测服务端金币 '金幣'
            // AA F7 B9 F4 会被 936 丢掉 AA F7、只剩 B9 F4 解成「刽」），
            // 这段其实是服务端 exe 里硬编码的 cp950 繁体字面量（ObjBase.pas@6742）。
            if (StrictDown != null)
            {
                try { return ToSimplified(StrictDown.GetString(t)); } catch { }
            }
            return g;
        }

        /// <summary>
        /// 这次 936 解码是否「干净」：解出的非 ASCII 字数必须等于原始双字节对数，
        /// 且每个字都要落回 GB2312 一级/二级汉字区（0xB0A1-0xF7FE）。
        /// <para>
        /// 为什么不能只看「解码是否抛异常」：Windows 的 cp936 对扩展区/用户区字节
        /// 不报错而是**静默丢弃或映射成扩展字符**，所以 Big5 字面量在 936 下不会失败，
        /// 只会变成「少字」或「怪字」。字数对齐 + 区段检查两步合起来才是可靠判据。
        /// </para>
        /// </summary>
        private static bool IsPlainGbName(string s, byte[] src)
        {
            int pairs = 0;
            for (int i = 0; i < src.Length; i++)
            {
                if (src[i] >= 0x80) { pairs++; i++; }
            }
            int han = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch < 0x80) continue;
                if (ch == '\uFFFD') return false;
                han++;
                byte[] e = Up.GetBytes(s.Substring(i, 1));
                if (e.Length != 2) return false;
                if (e[0] < 0xB0 || e[0] > 0xF7 || e[1] < 0xA1 || e[1] > 0xFE) return false;
            }
            return han == pairs;
        }
        /// <summary>收包解码用的代码页（MirSocket / Actors 的字段解析都走这个，解出来已是简体）</summary>
        public static Encoding Encoding => Down;
        /// <summary>发包编码用的代码页</summary>
        public static Encoding EncodeEncoding => Up;

        /// <summary>
        /// 下行「渠道不确定」的文本解码：聊天类消息（SM_HEAR/CRY/WHISPER/GROUP/GUILD/SYSMESSAGE）
        /// 与角色名在同一个通道里混着两种来源 ——
        /// ①服务端 exe 里编译进去的繁体字面量（cp950）；
        /// ②服务端运行期读到的 GBK 数据/玩家发言（936）。
        /// <para>
        /// **不能靠「严格解码是否抛异常」判定**：cp950 宽松映射会把 GBK 的双字节当成 Big5 合法码位，
        /// 绝大多数简体句子都能「解成功」，于是「先试 cp950、成功就用」= 一律出乱码。
        /// 2026-11-08 的「蓝底白字公告乱码」就是这么来的：公告正文来自
        /// <c>Mir200\Notice\LineNotice.txt</c>（GBK 简体，8853 B），服务端
        /// <c>UsrEngn.pas@2152-2157</c> 每 5 分钟 <c>hum.SysMsg(LineNoticeList[i], 2)</c> →
        /// <c>ObjBase.pas@12805</c> <c>RM_SYSMSG_BLUE = MakeWord(255,252)</c>，字节原样透传到客户端。
        /// </para>
        /// <para>
        /// 改为按**字节所在的码表区段**投票（两套标准的常用区互斥性很强）：
        /// ①GB2312 汉字区 0xB0A1..0xF7FE —— 简体文本里几乎每个双字节都落在这里；
        /// ②Big5 常用字区 0xA440..0xC67E —— 繁体文本里大多落在这里，而 GB2312 的尾字节恒为 0xA1..0xFE、
        /// Big5 常用的尾字节有一半在 0x40..0x7E，所以简体文本在 ② 里的命中率明显偏低。
        /// 两个比例相差 ≥0.15 才判为 GBK；双字节太少（&lt;4，多为 2~3 字的短名）时按台湾原版行为走 cp950。
        /// 语料实测（<c>autoenc5.txt</c>）：LineNotice 42 行 100% 判 GBK、脚本行 97.9%、
        /// 服务端 *.pas 里 276 条 Big5 字面量 100% 判 cp950。
        /// </para>
        /// </summary>
        public static string GetStringAuto(byte[] b)
        {
            if (b == null || b.Length == 0) return string.Empty;
            int n = b.Length;
            while (n > 0 && b[n - 1] == 0) n--;              // 台湾 Decode6BitBuf 尾部会写 #0
            byte[] t = n == b.Length ? b : (n == 0 ? Array.Empty<byte>() : b[..n]);
            if (t.Length == 0) return string.Empty;

            // 2026-11-08 交易广播实测（raw 6bit 解出 20 字节）：
            //   b2e2 cad4 20 20 a9 4d b1 7a b6 7d a9 6c a5 e6 a9 f6 a1 43
            //   前 4 字节 = 角色名「测试」（GBK，本地建号 936 上行留下的历史数据）
            //   后 16 字节 = 服务端 exe 里的 cp950 字面量「  和您開始交易。」
            // 整串投票被文案拖成 cp950（gb2312 命中 2 / Big5 命中 9），名字就被解成「聆彸」。
            // 服务端 ObjBase.pas@13936 是 `UserName + '  和您開始交易。'` 拼串，所以「双空格」是
            // 名字与字面量之间天然的分界：前缀按 GBK（唯一的短名字通道）解、其余仍走投票。
            int sep = FindDoubleSpace(t);
            if (sep > 0 && sep <= 24)
            {
                byte[] head = t[..sep];
                byte[] rest = t[(sep + 2)..];
                string hs = DecodeNameShort(head);
                string rs = rest.Length == 0 ? string.Empty : GetStringAuto(rest[..]);
                return hs + "  " + rs;
            }

            return GetStringAutoCore(t);
        }

        /// <summary>在字节流里找 0x20 0x20（不是 UTF-16 意义上的空白，就是两个半角空格）。</summary>
        private static int FindDoubleSpace(byte[] t)
        {
            for (int i = 0; i + 1 < t.Length; i++)
                if (t[i] == 0x20 && t[i + 1] == 0x20) return i;
            return -1;
        }

        /// <summary>
        /// 短名字段解码：先 GBK（本地角色名一律 936 建立，见 SM_USERNAME 的说明），
        /// 若 GBK 解出替换符（说明这段其实不是 GBK）再退回投票逻辑（cp950）。
        /// </summary>
        private static string DecodeNameShort(byte[] head)
        {
            if (StrictUp != null)
            {
                try
                {
                    string s = StrictUp.GetString(head);
                    if (s.Length > 0 && !s.Contains('\uFFFD')) return s;
                }
                catch { }
            }
            try
            {
                string s = Up.GetString(head);
                if (s.Length > 0 && !s.Contains('\uFFFD')) return s;
            }
            catch { }
            return GetStringAutoCore(head);
        }

        /// <summary>原投票式判定（拆出来供分段解码复用）。</summary>
        private static string GetStringAutoCore(byte[] t)
        {
            if (t.Length == 0) return string.Empty;

            // GBK 优先：936 严格解码成功且字节落在 GB2312 区段（全角标点放行）即判 GBK。
            // 比码区投票可靠：重叠区短句（如「变更攻击模式：」）投票差值不足，会被误判成 Big5。
            if (StrictUp != null)
            {
                try
                {
                    string g = StrictUp.GetString(t);
                    if (!g.Contains('\uFFFD') && IsLikelyGbkStrict(t)) return g;
                }
                catch { }
            }

            if (LooksLikeGbk(t))
            {
                if (StrictUp != null)
                {
                    try { return StrictUp.GetString(t); } catch { }
                }
                return Up.GetString(t);
            }
            if (StrictDown != null)
            {
                try { return ToSimplified(StrictDown.GetString(t)); } catch { }
            }
            if (StrictUp != null)
            {
                try { return StrictUp.GetString(t); } catch { }
            }
            return Down.GetString(t);
        }

        /// <summary>
        /// 严格 GBK 区段校验：字节流由 ASCII + GB2312 汉字（首 B0-F7 / 尾 A1-FE）+ 全角标点
        /// （首 A1-A3）组成，且至少含一个非 ASCII 双字节。落在 Big5 独有码位（尾 40-7E 等）的对判 false。
        /// </summary>
        private static bool IsLikelyGbkStrict(byte[] t)
        {
            int han = 0;
            for (int i = 0; i < t.Length; i++)
            {
                byte c = t[i];
                if (c < 0x80) continue;                       // ASCII
                if (i + 1 >= t.Length) return false;          // 孤立首字节
                byte d = t[i + 1];
                if (c >= 0xA1 && c <= 0xA3) { han++; i++; continue; }                 // 全角标点/符号
                if (c >= 0xB0 && c <= 0xF7 && d >= 0xA1 && d <= 0xFE) { han++; i++; continue; } // GB2312 汉字
                return false;
            }
            return han > 0;
        }

        /// <summary>
        /// 玩家发言广播的按段解码：台湾 <c>ObjBase.pas</c> 的四种拼串
        /// （<c>@2313</c> 普通 <c>UserName + ': ' + saystr</c>、<c>@11705</c> 组队、<c>@11711</c> 行会、
        /// <c>@11724</c> 吼叫 <c>'(!)' + UserName + ':' + str</c>）。
        /// <para>
        /// 前段是角色名（DB 的 GBK），后段是玩家正文（上行的 cp950），整串投票必然被正文带偏
        /// （实测「魔法师」被 cp950 解成「蔼杨呇」），所以按第一个 <c>:</c> 切开分别解。
        /// 切点是 ASCII 冒号必须落在前 24 字节内，超出就认为这条不是「名字: 正文」形状，退回整体投票。
        /// </para>
        /// </summary>
        public static string GetSayAuto(byte[] b)
        {
            if (b == null || b.Length == 0) return string.Empty;
            int n = b.Length;
            while (n > 0 && b[n - 1] == 0) n--;
            if (n == 0) return string.Empty;
            byte[] t = n == b.Length ? b : b[..n];

            int colon = -1;
            for (int i = 0; i + 1 < t.Length && i <= 24; i++)
            {
                if (t[i] == 0x3A) { colon = i; break; }
            }

            if (colon > 0)
            {
                int nameStart = 0;
                if (colon >= 3 && t[0] == 0x28 && t[1] == 0x21 && t[2] == 0x29) nameStart = 3;  // '(!)'
                byte[] nm = t[nameStart..colon];
                if (nm.Length > 0)
                {
                    string nmS = DecodeNameShort(nm);
                    int restStart = colon + 1;
                    while (restStart < t.Length && t[restStart] == 0x20) restStart++;  // 吃掉 ": " 的空格
                    byte[] rest = t[restStart..];
                    string restS = rest.Length == 0 ? string.Empty : GetStringAuto(rest);
                    string prefix = nameStart == 3 ? "(!)" : string.Empty;
                    return prefix + nmS + ":" + (restS.Length == 0 ? string.Empty : " " + restS);
                }
            }

            return GetStringAuto(t);
        }

        /// <summary>
        /// 双字节区段投票：判「这段字节更像 GBK 简体」还是「更像 cp950 繁体」。
        /// 只看成对的双字节（首字节 ≥0x80），单字节 ASCII 不计票。
        /// </summary>
        private static bool LooksLikeGbk(byte[] t)
        {
            int pairs = 0, gb2312 = 0, big5Common = 0;
            for (int i = 0; i < t.Length; i++)
            {
                byte c = t[i];
                if (c < 0x80) continue;                      // ASCII 不参与投票
                if (i + 1 >= t.Length) break;                 // 尾部孤立首字节
                byte d = t[i + 1];
                pairs++;
                if (d >= 0xA1 && d <= 0xFE && c >= 0xB0 && c <= 0xF7)
                    gb2312++;                                // GB2312 一级+二级汉字区
                if (c >= 0xA4 && c <= 0xC6 && ((d >= 0x40 && d <= 0x7E) || (d >= 0xA1 && d <= 0xFE)))
                    big5Common++;                            // Big5 常用字区 0xA440..0xC67E
                i++;
            }
            if (pairs < 4) return false;                     // 太短无法判：按台湾原版走 cp950
            return (gb2312 - big5Common) * 100 >= pairs * 15;
        }

        // ------------------------------------------------------------------
        //  繁 → 简
        // ------------------------------------------------------------------
        // 用户硬约束：C# 客户端**只显示简体中文**，不显示繁体（台湾原版把 Big5 字面量直接
        // 交给 GDI 画繁体）。这里在「解码出口」统一做一次转换，不动协议字节：
        //   上行发包仍按 GBK 原文（服务端按字节比较，转了会查不到网关）
        //   下行收包按 cp950 解出字符后再 LCMapStringEx 映射成简体
        private const uint LCMAP_SIMPLIFIED_CHINESE = 0x02000000;

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        private static extern int LCMapStringEx(
            string lpLocaleName, uint dwMapFlags, string lpSrcStr, int cchSrc,
            [System.Runtime.InteropServices.Out] System.Text.StringBuilder lpDestStr, int cchDest,
            IntPtr lpVersionInformation, IntPtr lpReserved, IntPtr lpSortHandle);

        private static readonly object _simpLk = new object();
        private static bool _simpBroken;   // 系统不支持简繁映射时置位，之后直接返回原文，不再每次试

        /// <summary>繁体字转简体（幂等；ASCII 串原样返回）。失败时原样返回，绝不抛。</summary>
        public static string ToSimplified(string s)
        {
            if (string.IsNullOrEmpty(s) || _simpBroken) return s;
            bool need = false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] > 0x7F) { need = true; break; }   // 只有非 ASCII 才可能含繁体
            }
            if (!need) return s;
            try
            {
                lock (_simpLk)
                {
                    if (_simpBroken) return s;
                    var sb = new System.Text.StringBuilder(s.Length * 2 + 2);
                    int n = LCMapStringEx("zh-CN", LCMAP_SIMPLIFIED_CHINESE, s, s.Length, sb, sb.Capacity,
                                          IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    if (n <= 0)
                    {
                        _simpBroken = true;
                        return s;
                    }
                    sb.Length = n;
                    return sb.ToString();
                }
            }
            catch
            {
                _simpBroken = true;
                return s;
            }
        }

        // ------------------------------------------------------------------
        //  简 → 繁（上行）
        // ------------------------------------------------------------------
        // 服务端是 cp950（Big5）。客户端只让用户输入/显示简体，但简体字在 Big5 里没有码位，
        // 直接 <see cref="TwRaw"/> 编码会被替换成 '?'：实测发「测试乱码」→ 服务端广播回来就是「????」。
        // 所以玩家正文上行前必须先映射成繁体，服务端按繁体存/转发，回来再 ToSimplified 还原成简体。
        private const uint LCMAP_TRADITIONAL_CHINESE = 0x04000000;

        private static readonly object _tradLk = new object();
        private static bool _tradBroken;

        /// <summary>简体转繁体（幂等；纯 ASCII 串原样返回）。失败时原样返回，绝不抛。</summary>
        public static string ToTraditional(string s)
        {
            if (string.IsNullOrEmpty(s) || _tradBroken) return s;
            bool need = false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] > 0x7F) { need = true; break; }
            }
            if (!need) return s;
            try
            {
                lock (_tradLk)
                {
                    if (_tradBroken) return s;
                    var sb = new System.Text.StringBuilder(s.Length * 2 + 2);
                    int n = LCMapStringEx("zh-TW", LCMAP_TRADITIONAL_CHINESE, s, s.Length, sb, sb.Capacity,
                                          IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    if (n <= 0)
                    {
                        _tradBroken = true;
                        return s;
                    }
                    sb.Length = n;
                    return sb.ToString();
                }
            }
            catch
            {
                _tradBroken = true;
                return s;
            }
        }

        /// <summary>把内层代码页的 GetString 全部套上繁→简的转发编码。</summary>
        private sealed class SimplifiedEncoding : Encoding
        {
            private readonly Encoding _inner;
            internal SimplifiedEncoding(Encoding inner) { _inner = inner; }

            public override int GetByteCount(char[] chars, int index, int count) => _inner.GetByteCount(chars, index, count);
            public override int GetByteCount(string s) => _inner.GetByteCount(s);
            public override byte[] GetBytes(string s) => _inner.GetBytes(s);
            public override byte[] GetBytes(char[] chars, int index, int count) => _inner.GetBytes(chars, index, count);
            public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
                => _inner.GetBytes(chars, charIndex, charCount, bytes, byteIndex);
            public override int GetCharCount(byte[] bytes, int index, int count) => _inner.GetCharCount(bytes, index, count);
            public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
                => _inner.GetChars(bytes, byteIndex, byteCount, chars, charIndex);
            public override string GetString(byte[] bytes) => ToSimplified(_inner.GetString(bytes));
            public override string GetString(byte[] bytes, int index, int count) => ToSimplified(_inner.GetString(bytes, index, count));
            public override int GetMaxByteCount(int charCount) => _inner.GetMaxByteCount(charCount);
            public override int GetMaxCharCount(int byteCount) => _inner.GetMaxCharCount(byteCount);
            public override Encoder GetEncoder() => _inner.GetEncoder();
            public override Decoder GetDecoder() => _inner.GetDecoder();
            public override int CodePage => _inner.CodePage;
            public override string WebName => _inner.WebName;
        }
    }


    /// <summary>
    /// 台湾 <c>Grobal2.pas@30-36</c> 的 TDefaultMessage —— 共 12 字节。
    /// <code>
    /// TDefaultMessage = record
    ///    Recog:  integer;  //4
    ///    Ident:  word;     //2
    ///    Param:  word;     //2
    ///    Tag:    word;     //2
    ///    Series: word;     //2
    /// end;
    /// </code>
    /// </summary>
    public struct DefaultMessage
    {
        public const int SIZE = 12;

        public int Recog;     // 4 字节
        public ushort Ident;  // 2
        public ushort Param;  // 2
        public ushort Tag;    // 2
        public ushort Series; // 2

        /// <summary>Grobal2.pas@1781-1790：MakeDefaultMsg(msg, soul, wparam, atag, nseries)。</summary>
        public static DefaultMessage Make(ushort ident, int recog, ushort param, ushort tag, ushort series)
        {
            DefaultMessage m;
            m.Recog = recog;
            m.Ident = ident;
            m.Param = param;
            m.Tag = tag;
            m.Series = series;
            return m;
        }

        public byte[] ToBytes()
        {
            byte[] b = new byte[SIZE];
            BitConverter.GetBytes(Recog).CopyTo(b, 0);
            BitConverter.GetBytes(Ident).CopyTo(b, 4);
            BitConverter.GetBytes(Param).CopyTo(b, 6);
            BitConverter.GetBytes(Tag).CopyTo(b, 8);
            BitConverter.GetBytes(Series).CopyTo(b, 10);
            return b;
        }

        public static DefaultMessage FromBytes(byte[] b, int offset)
        {
            DefaultMessage m;
            m.Recog = BitConverter.ToInt32(b, offset);
            m.Ident = BitConverter.ToUInt16(b, offset + 4);
            m.Param = BitConverter.ToUInt16(b, offset + 6);
            m.Tag = BitConverter.ToUInt16(b, offset + 8);
            m.Series = BitConverter.ToUInt16(b, offset + 10);
            return m;
        }

        public override string ToString()
            => $"Ident={Ident} Recog={Recog} Param={Param} Tag={Tag} Series={Series}";
    }
}
