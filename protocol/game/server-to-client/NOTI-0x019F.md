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

`ClientStatic`。原始 A21 `1F8244D3…`，对应 `ClientEvidence/binaries/DNF.unpacked-b1-full-e5a34bbf.exe` SHA-256 `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`。本节优先于机器区里由参照源码附会的非空字段语义。

- `Confirmed`。RVA `0x0120E7A3` 读 `u16` 个数；循环内 `0x0120E7FF` 读 `u16` 映射键，传 `0x019E2EF0`（`0x0120E808`）。找不到映射对象时处理提前结束。对象存在时按上下文走 `0x01212A00` 或 `0x012161F0`。
- `Confirmed`。第一分支 `0x01212A88` 调 `0x00FE16A0` 使用本地文案（`0x026C14C0` 参数 `0x26F`），`0x01212A94` 调 `0x00FE2930` 直接读一个 `u8`，`0x01212AA0` 调 `0x00FE16F0` 读职业上下文的两个单字节。当前编码器和参照编码器都在映射键后先写 `i32` 名称长度与名称字节，和这一分支冲突。
- `Confirmed`。第一分支在上述头部后读另一个 `u16`，再调属性、装备读取 helper，并在 `0x01212ADB–0x01212B6B` 依次读 `u8` 数量、`u8` 附带值、技能循环 `u8/u16/u8`。技能循环以接收到的 `u16` 匹配选中技能并取等级。机器区把数量后的字节叫作“支援兵等级”，实际消费者尚需差分确认它的业务含义。
- `Confirmed`。第二分支 `0x012161F0 → 0x01207C20` 在配置对象、状态及装备路径上有不同条件。两条解析路径完整的可选字段、映射键对应的实体和触发场景仍待实帧／运行时读取跟踪。

`70Reference`。`Research/1995chen-dnf/build/dnf_data/home/template/init/df_game_r`（SHA-256 `DD0AE672B1DCE3FF9C6C403BEAEC71B3EF666B14DEB567D4CAB0DA99D8711F9E`）中，`CUser::SendTagCharacInfo`（`0x086903F8`）调用 `CUser::MakeTagCharacInfo`（`0x08690776`）。70 的 record 确实先写 `get_unique_id()` 的 `u16`，再写 `i32` 名称长度和名称，随后用 `u8` 写选中技能，技能项也是 `u8/u8/u8`。这部分只作对照，与 A21 的定宽技能字段存在版本差异。

`WireCaptured`。归档 [A21 入场对账](../../patterns/data/traces/a21-world-entry-20260823.log) 的 [L] 参照入场顺序未列本帧；历史本仓一侧的对照记为 2 字节。历史 A12 空体读取记录仍见上节。现有归档无法给出非空选定或进图投影的 A21 样本。

`CurrentImplementation`。 [地下城入口](../../../Server/src/Dfo.Server.Protocol/Game/DungeonEntry/) 仍有 `count=0` 发送路径。 [状态同步编码器](../../../Server/src/Dfo.Server.Protocol/Game/StateSynchronization/StateSynchronizationPayloadCodec.Entry.cs) 的非空形状未接入选角出站，当前已知读序冲突使其不能用于 #411。空 `count` 分支本身只证明不进入记录循环，取消后 UI 与角色状态清理时序待取证。

`Unknown`。城镇选择、取消、更换、重登及普通进图的真实出站位置，非空记录读取终点、召唤的模式限制和反馈。先用可完成该流程的参照服采城镇选择、取消、重登、普通地下城入场及首次召唤，记录双向帧、读取 RVA 和界面状态。 [取证与验收步骤](../../../Document/tasks/a21-issue-411/user-test.md)。
