namespace MirClient;

/// <summary>
/// 客户端行为开关 / 可调参数集中配置。
/// 以后新增的客户端可控行为、默认参数统一放在这里，便于集中查找和修改；
/// 不要把这类开关散落到各业务文件里。
/// </summary>
public static class ClientConfig
{
    /// <summary>
    /// 常显怪物（以及其他非自身角色）头顶血条。
    /// <para>true  ：忽略 M2 下发的开/关血条控制（SM_OPENHEALTH / SM_CLOSEHEALTH），
    /// 所有存活的非自身 actor 头顶一直显示血条；</para>
    /// <para>false ：保持原版逻辑，只有被 M2 点亮血条开关（BoOpenHealth / BoInstanceOpenHealth）
    /// 的 actor 才显示血条。</para>
    /// </summary>
    public static bool AlwaysShowMonsterHealthBar = true;

    /// <summary>是否在血条上方绘制文字血量（本人常驻；远端被攻击后才显示）。
    /// false 时所有头顶文字血量都不画。</summary>
    public static bool ShowHpText = true;

    /// <summary>是否启用「按住 Z 键显示地面物品名称」快捷键。
    /// <para>true  ：地面物品名称平时隐藏，按住 Z 期间一直显示（松开隐藏）；</para>
    /// <para>false ：不启用该快捷键，物品名称不随 Z 切换。</para></summary>
    public static bool GroundItemKeyToggle = true;
}
