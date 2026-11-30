# NOTI `0x012B` `MEMBER_BONUS_FATIGUE_LIMIT`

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
| Type | `0x012B` | 同上 |
| 名称 | `MEMBER_BONUS_FATIGUE_LIMIT` | upstream NotiPacketType |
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
| handler 入口 | `0x00D8FD50` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x012B）

**ClientStatic / Confirmed**。RVA `0x00D9AE11–0x00D9AE1F` 注册 `0x00D8FD50–0x00D8FDC7`。接收器从本地 RVA `0x03675648/4C` 取两个值，格式化 DSTR `0xA545` 后经 `0x01660620` 投递界面消息。已确认不读取正文，也不改变角色疲劳。线长待原帧。

**ContentStatic / Confirmed**。dev 与 upstream 的 DSTR ID `42309` 一致。中文、英文明确说明师徒疲劳奖励达到每日上限。日文另说明翌日 6 点重置及角色、账号两个上限。主镜像所在的现行 JP 活动开关仍待证。

**CurrentImplementation / Unknown**。本服 `0x0024` 同步角色疲劳，黑钻是个人加成，队伍邀请仅展示剩余疲劳。师徒目前列在[玩法普查](../../../Document/A21玩法与系统全集第一轮普查.md#L114)待核开启范围。参照 S4A21 只见本通知枚举，旧师徒邀请和名册素材无法证明日服本版完整可用。未找到当前原帧。

六份登记 A21 RVA 镜像上所核接收器一致，基址 `0x00400000`，主镜像 SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。
