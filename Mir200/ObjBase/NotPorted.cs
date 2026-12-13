using System;

namespace Mir200
{
    /// <summary>
    /// 尚未移植的方法体会调用它抛异常，避免“空实现”静默产生错误行为。
    /// M4b 逐块填充 ObjBase 方法体时，替换掉对应的 Throw 调用。
    /// </summary>
    public static class NotPorted
    {
        public static Exception Error(string name)
            => new NotImplementedException("[未移植] " + name + " —— 见 PORTING_STATUS.md");

        public static void Throw(string name) => throw Error(name);
    }

    /// <summary>
    /// Delphi 中 PTUserItem 指向 TUserItem 记录（可修改、有别名语义）。
    /// C# 用引用包装类表达，等价于“指向记录的指针”。
    /// </summary>
    public class TUserItemRef
    {
        private static int _nextId = 1;

        /// <summary>
        /// 对象唯一标识。原代码把记录指针直接强转成 Longint 作为 Id（见 TMapItemRef），
        /// C# 里用自增编号代替。
        /// </summary>
        public readonly int Id = _nextId++;

        public Common.TUserItem Value;

        public TUserItemRef() { }
        public TUserItemRef(Common.TUserItem v) { Value = v; }
    }

    /// <summary>Delphi 中 PTMapItem 指向 TMapItem 记录。</summary>
    public class TMapItemRef
    {
        private static int _nextId = 1;

        /// <summary>
        /// 对象唯一标识。原代码把记录指针直接强转成 Longint 作为 Id，
        /// C# 里用自增编号代替（同样唯一、稳定）。
        /// </summary>
        public readonly int Id = _nextId++;

        public Common.TMapItem Value;

        public TMapItemRef() { }
        public TMapItemRef(Common.TMapItem v) { Value = v; }
    }
}
