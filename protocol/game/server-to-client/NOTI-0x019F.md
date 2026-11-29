# NOTI `0x019F` `TAG_CHARACTER_INFO`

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
| Type | `0x019F` | 同上 |
| 名称 | `TAG_CHARACTER_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 36 + n×4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | record 数量：有支援兵时写 1，空 body 写 0 | High | 上游 Network/Builders/Init/StrikerSupportTagCharacterPacketBuilder.cs:130 WriteUInt16(1) 为 body 首字段；Network/Builders/Init/StrikerSupportTagCharacterBodyBuilder.cs:27 空 body 为 {0x00,0x00}，取自 `[ebp - 4]` |
| 2 | 2 | `u16` | 映射后的角色 id（mappedCharacterId，取当前激活角色 id 低 16 位） | High | 上游 Network/Builders/Init/StrikerSupportTagCharacterPacketBuilder.cs:119 传 checked((ushort)activeCharacterId)，:158 WriteUInt16(mappedCharacterId) 为 record 首字段，取自 `[ebp - 8]` |
| 4 | 1 | `u8` | 支援兵角色名 dstr（i32 长度 + 原始字节） | High | 上游 Network/Builders/Init/StrikerSupportTagCharacterPacketBuilder.cs:159 WriteDstr(supportName)，取自 `[ebp - 1]` |
| 5 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 6 | 1 | `u8` | unknown | — | 接收指令，取自 `[esi + 4]` |
| 7 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x408]` |
| 9 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x13e]` |
| 10 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x140]` |
| 11 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x148]` |
| 15 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x184]` |
| 19 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x194]` |
| 20 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x1b8]` |
| 22 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x14c]` |
| 26 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x17c]` |
| 30 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x170]` |
| 31 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x13f]` |
| 32 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x190]` |
| 34 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x3f9]` |
| 35 | 1 | `u8` | 支援兵等级 level | High | 上游 Network/Builders/Init/StrikerSupportTagCharacterPacketBuilder.cs:160 WriteByte(level)，取自 `[ebp - 0x402]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 1 | `u8` | 技能快捷槽位 Slot | High | 上游 Network/Builders/Init/StrikerSupportTagCharacterPacketBuilder.cs:182 WriteByte(skill.Slot) 为每条技能项首字节，取自 `[ebp - 0x401]` |
| &nbsp;&nbsp;↳&nbsp;1 | 2 | `u16` | 技能 id | High | 上游 Network/Builders/Init/StrikerSupportTagCharacterPacketBuilder.cs:183 WriteUInt16(skill.SkillId)，取自 `[ebp - 0x400]` |
| &nbsp;&nbsp;↳&nbsp;3 | 1 | `u8` | 技能等级 | High | 上游 Network/Builders/Init/StrikerSupportTagCharacterPacketBuilder.cs:184 WriteByte(skill.Level)，取自 `[ebp - 0x3fa]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x0120E790` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- rks:a12:begin -->

> **本区结论得出于 A12 客户端**（SHA-256 `F78F0AEA…`），**A21 上尚未复核**。
> 按迁移规则，本协议在 A21 上重做完成后整区删除；在那之前它是脚手架，不是 A21 的记录。
> 迁移状态见[协议清单](../../catalog.md#a12-内容的退场)。

## 实测字段表（运行时读取跟踪）

客户端**实际**读取这条协议的方式，由运行时读取跟踪测得（做法见 [game-receive](../../patterns/game-receive.md#四个原语是唯一出口)）。

**本节优先于机器区的 Body 表。** 机器区那张表由静态走图产出，在 S→C 上普遍止步于打包区，给出的是下界；载荷多形时它只描述其中一形，却读起来像描述了整条协议。本节是实测，但**只给边界，不给含义**——`含义` 一列留给人填，偏移已确证之后用实机改值做差分是最便宜的填法。

### 形状 body 2 字节

| Offset | Size | Enc | 读取者 RVA | 实测值 | 含义 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | `0x00D61338` | 0 | — |

读取 1 次，消费到偏移 **2**。


## 证据与样本

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

观察记录见上方「实测字段表」，其证据是归档的运行时读取跟踪
[read-trace-20260817-entry-batch](../../patterns/data/traces/read-trace-20260817-entry-batch.log)。
尚无单帧 hex 样本；取得后按 `<type>-<日期>-<序号>.hex` 存入同级 `samples/`。

## 服务端实现映射

尚未实现。**注意**：本协议已在实机流量里出现（见上方实测字段表），"尚未实现"指的是
服务端侧没有对应 slice，不是"没观察到"。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->

<!-- rks:a12:end -->

## A21 非空记录取证

**WireCaptured / ClientVerified**。2026-11-29 原生 A21 连接隔离的 ServerS4A21 参照服。玩家用狂战弑天选定同账号角色 1123 的幻影剑舞，并在普通图成功召唤。选定、返回选人后再入场和普通图入场时收到三个逐字节相同的 1871 字节正文。选定通知紧随 CMD `0x01E8`，重选角色时在 `0x00CD` 与 `0x00B1` 之间，进图时在 `0x0067` 之后、地图载入帧之前。 [正文样本](samples/NOTI-0x019F-20261129-01.hex) [测试记录](../../../Document/tasks/a21-issue-411/verification.md)

### 该样本的正文

| 偏移 | 类型 | 字段及样本 |
|---:|---|---|
| 0 | `u16` | 记录数 1。历史空形状为 `00 00` |
| 2 | `u16` | 使用该支援兵的角色映射键 `8` |
| 4 | `dstr` | `i32` 长度 4 和 4 字节名称 `1123` |
| 12 | `u8,u8,u8` | 等级 86、职业 0、打包转职 `0x21` |
| 15 | `u16` | 已选技能 `0x0049` |
| 17 | `u32` | 战斗属性块长度 88 |
| 21 | 88 字节 | 战斗属性块，起始 `98 D0 00 00 A0 73 00 00`，末 6 字节 `64 00 00 00 00 00` |
| 109 | `u8` + 变长记录 | 23 条已穿戴装备／外观记录，采用 NOTI 2 穿戴条目结构 |
| 1692 | `u32` | 称号外观字段 |
| 1696 | `u8,u8` | 技能项数 42、技能树标记 `FF` |
| 1698 | `42 × (u8,u16,u8)` | 技能槽、技能 ID、等级 |
| 1866 | 5 字节 | 尾部 `6F 00 00 00 00`，各字节业务语义待确认 |

`ClientStatic`。A21 b1 SHA-256 `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`。RVA `0x0120E7A3` 读 `u16` 个数，`0x0120E7FF` 读映射键，经 `0x019E2EF0` 取对象。后续存在两条分支 `0x01212A00` 和 `0x012161F0`。前者在 `0x01212A88` 使用本地文案，随后直接读取等级及职业字节，技能循环在 `0x01212ADB–0x01212B6B`。该静态路径与本次带 dstr 的样本头不同。它的触发条件及读取边界待运行时差分。历史 A12 空体读取见上节。

`CurrentImplementation`。选定、重进选角及普通图入场共用正文编码器。装扮规则按当前穿戴补齐空槽，默认装扮只存在于支援兵投影。协议层检查技能字段宽度，超限时拒绝新选择，已保存关系在本次出站中省略。城镇只投影当前角色拥有的关系。普通非练习入口按参与者顺序聚合有效关系，其余副本入口保留空形状。取消发空形状。 [状态同步编码器](../../../Server/src/Dfo.Server.Protocol/Game/StateSynchronization/StateSynchronizationPayloadCodec.Entry.cs)

`ClientVerified`。候选分支 `2c5c23fa0` 的原生 A21 实测，玩家重开客户端后进图召唤幻影剑舞并通关，回城换为猛龙断空斩后再次进图召唤并通关。取消后重开客户端，支援兵页保持空白，进普通图无法召唤。 [候选实机记录](../../../Document/tasks/a21-issue-411/verification.md)

`Unknown`。组队双方的实际读取分支、练习与特殊副本行为、召唤次数或冷却均待候选分支 A21 补测。 [验收步骤](../../../Document/tasks/a21-issue-411/user-test.md)
