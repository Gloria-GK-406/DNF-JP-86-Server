# NOTI `0x009F` `POWER_WAR_START`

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
| Type | `0x009F` | 同上 |
| 名称 | `POWER_WAR_START` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：走遍可达调用图未发现任何取字段原语调用；该 handler 很可能不读 body（纯触发型）。**这是否证，不是证明**——需要正对照与盲区清单才能支撑该结论，参见 [game-settings 的否证方法](../../patterns/game-settings.md)。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00281CF0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x009F）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。

注册调用 RVA `0x00D5F858` 将 NOTI `0x009F` 绑到 `0x00281CF0`，该入口直接跳到 RVA `0x01E31720`，执行 `ret` 返回。B1 完整 PE SHA-256 `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8` 的注册、跳板和终点窗口一致。该接收路径无正文或业务消费。历史日服实际发送与否仍待归档帧。

**CurrentImplementation（`86259f8a9`）**。本服无此下行注册。同号 [`C→S CMD 0x009F`](../client-to-server/0x009F.md) 是幻影塔的现行入口。
