# NOTI `0x02E8` `EPIC_PIECE_EXCHANGE_NPC`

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
| Type | `0x02E8` | 同上 |
| 名称 | `EPIC_PIECE_EXCHANGE_NPC` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D484F0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02E8）

**ClientStatic / Confirmed**。RVA `0x00D60049` 登记 `0x00D484F0`，`0x00D484FE` 唯一读 `u8`。日志名 `isEnableHellGbriel`。`0x00D48544–0x00D4856E` 先调用 `0x000CCEF0` 重置交易状态，再把字段归一为出现标志。重置将五个候选、目标装备和碎片 ID 设为 `-1`，并清零换料已用次数和已成交标志。零值不生成实体。非零进入 `0x000CD2F0`，检查地下城及地图对象，在创建前检查现有交换角色，`0x000CD3FD–0x000CD407` 从配置取模板，`0x000CD47B` 登记地图实体。重发通知也会重置本地状态，回房需要核对原生同步方式。

**ClientStatic / Confirmed**。RVA `0x0135B63D–0x0135B68E` 比对 NPC 角色能力和配置模板 ID。交互分支 `0x021AAF2F–0x021AAF76` 检查已成交标志，未成交时打开 `0x362`，已成交则用文本 `0xC09B` 打开提示窗。`0x001175F0` 构造 `0x362`。本轮直接复核 ClientEvidence 的 `DNF.unpacked-b1-full-e5a34bbf.exe`（`E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`）及 `DNF.unpacked-b1-debug-d7618a10.exe`（`D7618A102251F1DB724F2514C74A4CC855DF26E6A4BC308F8EE9F2397DB0A99A`），上述复核区间字节一致。

**ContentStatic / Confirmed**。PvfProbe 直接读取 `content:0.3.3-dev.1`（`A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`）和 `content:upstream-ref`（`8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`）。两份归档的 `Etc/EpicPieceShop.etc` 和 `npc/npc.lst` 将 `1130` 指向 `Gabriel_EpicPiece.npc`，脚本声明 `[epicpiece Trade]` 和 `[visible on dungeon clear] 1`，出现概率原值均为 `1`。既有 dev 导出地图扫描覆盖 14,475 张地图，封闭 NPC 段未发现固定摆放。候选及价格字段见 [NOTI 0x02E9](NOTI-0x02E9.md)。

**日服官方历史资料**。2016-04-12 Season4 Act17 加入该系统，深渊队伍通关时概率出现。每次出现可成交一次，队员使用兑换商店时限制通道门移动。实机仍需确认主动与随机深渊是否都覆盖、具体触发时点、受众与回房时序。官方没有给出概率分母。第三方 S4A21 v3.3 的 `EpicPieceShopDungeonNotifier.OnHellPartyCompletedAsync` 在深渊房完成判定，默认 3% 来自该端自己的配置。[日服更新公告](https://arad.nexon.co.jp/news/update_view.aspx?no=7191) · [玩法说明与截图](https://arad.nexon.co.jp/campaign/2016april_other.aspx)

**CurrentImplementation**。普通加百利金币商店走 `0x0117/0x0118`，已验 [CMD `0x0313`](../client-to-server/0x0313.md) 为图鉴制作。碎片商人的 [CMD `0x032E`](../client-to-server/0x032E.md) 等消息及本通知截至基线 `d51f0f5b3` 尚未接入。ServerS4A21（`5ea893b60`）仅见对应枚举。取证边界及验收顺序见 [#36 任务契约](../../../Document/tasks/epic-piece-exchange-36/TaskContract.md)。

**CurrentImplementation**。正式实现由深渊房清场的提交结果投影出现，队员进入已出现的房间时可以收到重投影。采样服的 `01` 已在 A21 主动深渊显示可交互商人。待验证回房投影、组队和随机深渊。 [隔离实机记录](../../../Document/tasks/epic-piece-exchange-36/Playtest.md) [JP86 服务端配置与验收](../../../Document/tasks/epic-piece-exchange-36/TaskContract.md)

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
