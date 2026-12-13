using Mir200.Compat;

namespace Mir200
{
    /// <summary>
    /// MasSock.pas TUserInfo（一个已连接的服务器）。
    /// 【实现】原文类型名与 RunSock 的 TUserInfo 冲突，这里改名并加注释。
    /// </summary>
    public class TMasSockUserInfo
    {
        public string SocStr = "";
        public object Socket;
    }

    /// <summary>
    /// MasSock.pas 19-108：TFrmMasSoc —— 主服监听 5600 端口，
    /// 给所有已连接的服务器广播 `(消息号/正文)`。界面去掉，socket 用 object 抽象。
    /// </summary>
    public class TFrmMasSoc
    {
        public const int MAS_PORT = 5600;

        public TList UserList = new TList();     // of TMasSockUserInfo

        public void FormCreate()
        {
            Globals.MasSockListenPort = MAS_PORT;
        }

        public void ClientConnect(object socket)
        {
            UserList.Add(new TMasSockUserInfo { SocStr = "", Socket = socket });
        }

        public void ClientDisconnect(object socket)
        {
            for (int i = 0; i < UserList.Count; i++)
            {
                if (ReferenceEquals(((TMasSockUserInfo)UserList[i]).Socket, socket))
                {
                    UserList.Delete(i);
                    break;
                }
            }
        }

        public void ClientRead(object socket, string text)
        {
            for (int i = 0; i < UserList.Count; i++)
            {
                var u = (TMasSockUserInfo)UserList[i];
                if (ReferenceEquals(u.Socket, socket))
                    u.SocStr += text;
            }
        }

        /// <summary>SendInterServerMsg（88）：`(消息号/正文)`，注意这里不再做 EncodeString。</summary>
        public void SendInterServerMsg(ushort msg, string body)
        {
            string str = "(" + msg.ToString() + "/" + body + ")";
            for (int i = 0; i < UserList.Count; i++)
            {
                var u = (TMasSockUserInfo)UserList[i];
                Globals.InterServerSendText?.Invoke(u.Socket, str);
            }
        }
    }
}
