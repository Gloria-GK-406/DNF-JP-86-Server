# NOTI `0x008B` `GIVE_ALARM`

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
| Type | `0x008B` | 同上 |
| 名称 | `GIVE_ALARM` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：handler 的取字段调用进入了被打包/混淆的代码区，静态跟不下去。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

静态跟不下去的调用目标：`0x0539F62E`、`0x056BD090`、`0x05800213`、`0x05902F66`

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D60C30` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x008B）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。

登记 RVA `0x00D889D0–0x00D889DC` 指向 `0x00D60C30`。VA `0x01160C44–0x01160C52` 以字面量 VA `0x0324696C` 的 `TOWNFIGHT_SIREN` 播放警报。VA `0x01160C5A` 检查加载 `etc/power.etc` 的管理对象标志，置位时在 `0x01160CA0–0x01160CA9` 请求切模块 8。[`NOTI 0x0080`](NOTI-0x0080.md) 建立战区房也使用该标志。可见接收路径未读正文。

**CurrentImplementation（`86259f8a9`）**。本服无此通知。待核原生日服警报触发、受众、实际线长与入场的相对顺序。
