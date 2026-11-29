# NOTI `0x00CF` `HELLPARTY_VALUE`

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
| Type | `0x00CF` | 同上 |
| 名称 | `HELLPARTY_VALUE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D4B910` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00CF）

**ClientStatic / Confirmed**。A21 登记 RVA 镜像 SHA-256 `6BD2746DA3858E6F29B3E2D386AF4938056269BAD6C9FFF9455E133E7D953507`，基址 `0x00400000`。登记 RVA `0x00D5F929` 指向 `0x00D4B910`，在 `0x00D4B922` 读 `u32` 并写 VA `0x03A5CEC0`。选图的 RVA `0x00D90202`、结算的 `0x00D5DC63` 也读取并更新同一状态，三者均有单人清零分支。

RVA `0x01F1030C–0x01F103BA` 将同一状态转成提示数值，`0x021FCE5C–0x021FCF4C` 将其用于图像透明度。A21 已有原生提示表明组队通关提高关注度，并提示低于 Lv70 的地下城不会出现深渊派对。这支持关注度语义，客户端显示换算不足以确定入场概率公式。

**CurrentImplementation（`86259f8a9`）**。本服未注册独立推送，[`0x001B` 选图字段](../../../Server/src/Dfo.Server.Protocol/Game/DungeonSelection/DungeonSelectionSlice.cs#L284) 与 [`0x0023` 结算字段](../../../Server/src/Dfo.Server.Protocol/Game/DungeonClear/DungeonClearSlice.cs#L319) 均写零。需核对同一合格队伍通关及回选图时的关注度变化，确认独立 `0x00CF` 的触发。

**CurrentImplementation / Confirmed（`5fdebb56d`）**。[#431](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/431) 已合入 `HellPartyInterestNotification` 编码器，选图与符合条件的通关结算会投影队伍关注度，正式路径有自动验证。该 PR 的实机记录来自隔离原型，观察覆盖选图界面和结算投影。原服的发送时机和收件人、累积行为与随机触发规则仍待实帧。
