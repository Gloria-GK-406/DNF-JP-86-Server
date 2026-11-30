# NOTI `0x00E4` `REVIVAL_CHARAC_TIMEOUT`

<!-- rks:machine:begin -->

> **本区由静态分析自动生成，重新运行会整体覆盖；请勿手工编辑。**
> 需要修正字段含义时改 `patterns/data/meanings/*.tsv`，需要修正布局请改提取器。
> 本区之外的一切内容属于人工区，重新生成不会触碰。

## 身份

| 项 | 值 | 来源 |
|---|---|---|
| Endpoint | Game | 帧协议基线 |
| Direction | Server → Client | 接收注册表普查 |
| Command 族 | `0x00`（NOTI） | 客户端两张注册表的分表证据 |
| Type | `0x00E4` | 同上 |
| 名称 | `REVIVAL_CHARAC_TIMEOUT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：handler 的取字段调用进入了被打包/混淆的代码区，静态跟不下去。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

静态跟不下去的调用目标：`0x05800213`、`0x05902F66`

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D612D0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00E4）

**ClientStatic / Confirmed**。接收器 RVA `0x00D612D0–0x00D612F3` 通过 HUD getter `0x01F00930` 调用 `0x00F70BB0`。后者按 `(kind=3, iconId=0x60)` 从 `HUD+0xE48` 删除图标并复位提示框。专用链未读取正文，线上正文长度仍须原帧确认。原生枚举初始化将 `ENUM_NOTIPACKET_REVIVAL_CHARAC_TIMEOUT` 写入 VA `0x03B522B0`，距 NOTI 名称表零项 `0x03B51F20` 为 `0xE4 × 4`。

**ClientStatic / Confirmed**。设置函数 RVA `0x016858A0` 位于 VA `0x0330137C` 虚表的 `+0x140` 槽。它检查首参为当前本地角色且 HUD 存在，随后在 RVA `0x016858E9–0x01685902` 将对应图标的剩余及总时长都设置为 1,200,000 毫秒。该虚表的具体玩法与日文图标提示仍为 **Unknown**。

**ClientVerified / CurrentImplementation**。普通死亡 UI 自行显示约 10 秒倒计时，全灭后主线定时器投影回城。普通蜘蛛洞穴已验收单人和双人全灭、倒计时内复活取消回城及再次全灭回城。见[死亡与回城](../../../Document/地下城死亡第一阶段.md#L39)及[复活验收](../../../Document/复活币实现与实测-20260921.md#L16)。图标设置及其清除仍需独立取证。

两份登记 b1 镜像的相关接收器一致，基址 `0x00400000`。SHA-256 为 `e5a34bbfcf5f7da99a71cbe6c4a7d10dd8ed700c68059f2c7ddafa3f141c0ee8` 及 `dc322d8fb2a8a33fce31065ceeac5801ed854f34409190fe257aacf2663306e9`。
