# NOTI `0x013D` `END_PVP_RESULT`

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
| Type | `0x013D` | 同上 |
| 名称 | `END_PVP_RESULT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x023409D0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x013D）

**ClientStatic / Confirmed**。RVA `0x023409D0–0x02340A0D` 经 `0x01F00D00` 取决斗结果事件对象，`0x016182F0` 取当前阶段。对象存在且阶段非零时调用 `0x021E16D0(1)`。该通用推进函数从下一阶段开始检查 `this+0x1B4` 跳过集合，绕过其中的值后经 `0x021E0240` 写阶段。接收器无正文读取和固定目的阶段，实际线长待原帧。

**ClientStatic / Confirmed**。A21 的结果状态在 RVA `0x02303E7D–0x02303EA5` 读同一结果事件，阶段归零后进 `PREPAREWAIT`。本地计时在 `0x021E1F30/0x021E201D` 也调用同一推进函数。再战窗 `0x134` 由进入阶段 `0x15` 时打开。RVA `0x021DD421/428` 的默认初始化把 `0x15` 无条件放入跳过集合，须另证有模式覆盖其默认，见 [NOTI `0x013A`](NOTI-0x013A.md#a21-静态复核s2c-noti-0x013a)。

**WireCaptured / CurrentImplementation**。[现行 PvP 验收](../../../Document/tasks/pvp-duel/verification/acceptance-review-20261126.md#L10) 的 CH60、CH68、CH81 抓包各有 `10/16/6` 帧 NOTI `0x002F`，均未见 `0x013D`。CH81 结算帧后可见空 CMD `0x0039`。复用覆盖只裁定已验收的普通匹配、自由房及巅峰王者战，未证其他模式的主动推进条件。
