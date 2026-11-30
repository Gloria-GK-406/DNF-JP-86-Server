# NOTI `0x00BE` `DELETE_GUILD_AGIT`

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
| Type | `0x00BE` | 同上 |
| 名称 | `DELETE_GUILD_AGIT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：handler 的取字段调用进入了被打包/混淆的代码区，静态跟不下去。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

静态跟不下去的调用目标：`0x0581A3BD`、`0x0585D2F7`

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D8F100` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00BE）

**ClientStatic / Confirmed**。A21 登记 RVA 镜像 SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，基址 `0x00400000`。RVA `0x00D9AB9E` 登记处理器 `0x00D8F100`。它显示资源 `0x53F0`，按当前角色公会键找到基地对象，经 RVA `0x015F5170` 释放并清空公会对象 `+0x30`。角色在区域 8 时用手动离开基地的转场函数回原区域。各分支无正文读取。

**ClientStatic / High**。旧 NPC 菜单 66 是「废除公会大厅」，RVA `0x021A5926` 检查 NPC 角色键 `0x1D`、会长及基地状态，菜单经窗口 `0x273 → 0x274` 确认可发 CMD `0x00E5`。旧内容的博肯脚本有已注释的 `[delete guild agit]`，现行 dev 全量 NPC 导出没有该标记。现行创建公会自动获得默认基地，见[公会基地改版与实现](../../../Document/tasks/guild-system/a21-guild-base-upgrade.md)。

**CurrentImplementation（`86259f8a9`）**。本服无独立废除及本通知，解散公会走 `CMD 0x012F` 与 `NOTI 0x003D`。本裁定限现行内容，旧服发送和实际线长仍待历史留档。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
