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

## A21 队伍深渊关注度

**ClientStatic / Confirmed。** A21 b1 的 `VA 0x0114B922` 调用 `0x027C5310` 读取正文起始的一个 `u32`，随后写入保护标量 `VA 0x03A5CEC0`。`0x0114B9B2–0x0114BA54` 按当前队伍槽位人数判断，人数 ≤1 时以 0 覆盖该客户端值。该 handler 的确认消费为 4 字节，实际报文总长待实帧。`NOTI 0x001B` 的首字段写入同一标量，详见[进入选图状态](NOTI-0x001B.md#a21-深渊关注度初始投影)。

**ClientStatic / Confirmed。** 界面路径 `VA 0x0230F9BE–0x0230FB13` 重查人数，人数 ≤1 时清零，再读取同一标量用于界面计算。`VA 0x0230FE8C` 查中文资源 `25038`，提示组队通关会提高下一次遇到深渊派对的机会，并写明「低于Lv70的地下城内不会出现深渊派对」。同一界面的数值提示分支 `VA 0x023102A2–0x023103BA` 读取标量后，以有符号整数转浮点，乘以约 `1/99` 和 `100`，上限取 `100`，截断为整数后参与 `31375`「关注度」文字格式化。这是该分支的界面换算，服务端的累计单位、上限和触发概率为 Unknown。

**ClientStatic / Confirmed。** 普通深渊提示分支在 VA `0x023101DB` 和 `0x02310277` 先比较关注度是否为正，以及是否低于 HellParty 配置的 `+0x9C`。失败保留字符串 `31381`「无」。VA `0x029CE200–0x029CE233` 将 `[guide line value]` 读到同一偏移。开发 PVF 的值为 63，两台正运行的测试客户端均读到 63。服务端随机规则仍需另立证据。[NOTI 0x0023](NOTI-0x0023.md#a21-通关结算深渊关注度) 的结算尾部也写入该标量。

指令取自 `ClientEvidence/binaries/DNF.unpacked-b1-debug-ca7eca4e.exe`，SHA-256 `CA7ECA4E7A3701B7FC8E259115AEB28502778A33DF73EED3D501DDEEAE388D14`，ImageBase `0x00400000`。文案取自开发版与上游参照的 `dstr.dat` FILE/102，两份取样一致。用 [SC01 解码](../../patterns/data/probes/cmd-reason-messages-20260818.md#dstrdat-是个纯资源-dll解密只有三行)复查字符串 `25038 / 31375`。

**CurrentImplementation。** 服务端编码 4 字节小端 `u32`。在真实队伍打开选图和符合条件的普通通关打开结算时同步整数关注度。[编码器](../../../Server/src/Dfo.Server.Protocol/Game/Dungeons/HellPartyInterestNotification.cs) · [通关投影](../../../Server/src/Dfo.Server.Protocol/Game/DungeonClearCommandProjection.cs)

**ClientRuntime / 用户观察。** 2026-11-29 隔离服双人队打开选图后返城，两端客户端标量均为 80，用户悬停右上角关注度图标观察到「高」。该次使用 001B 与 00CF 两条投影。原服实际推送时机、收件人、退队重组恢复和随机触发时序仍待双向采样。[#140 取证步骤](../../../Document/tasks/a21-issue-140/evidence-and-acceptance.md#实机取证顺序)

## A21 静态复核（S2C NOTI 0x00CF）

**ClientStatic / Confirmed**。A21 登记 RVA 镜像 SHA-256 `6BD2746DA3858E6F29B3E2D386AF4938056269BAD6C9FFF9455E133E7D953507`，基址 `0x00400000`。登记 RVA `0x00D5F929` 指向 `0x00D4B910`，在 `0x00D4B922` 读 `u32` 并写 VA `0x03A5CEC0`。选图的 RVA `0x00D90202`、结算的 `0x00D5DC63` 也读取并更新同一状态，三者均有单人清零分支。

RVA `0x01F1030C–0x01F103BA` 将同一状态转成提示数值，`0x021FCE5C–0x021FCF4C` 将其用于图像透明度。A21 已有原生提示表明组队通关提高关注度，并提示低于 Lv70 的地下城不会出现深渊派对。这支持关注度语义，客户端显示换算不足以确定入场概率公式。

**CurrentImplementation（`86259f8a9`）**。本服未注册独立推送，[`0x001B` 选图字段](../../../Server/src/Dfo.Server.Protocol/Game/DungeonSelection/DungeonSelectionSlice.cs#L284) 与 [`0x0023` 结算字段](../../../Server/src/Dfo.Server.Protocol/Game/DungeonClear/DungeonClearSlice.cs#L319) 均写零。需核对同一合格队伍通关及回选图时的关注度变化，确认独立 `0x00CF` 的触发。

**CurrentImplementation / Confirmed（`5fdebb56d`）**。[#431](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/431) 已合入 `HellPartyInterestNotification` 编码器，选图与符合条件的通关结算会投影队伍关注度，正式路径有自动验证。该 PR 的实机记录来自隔离原型，观察覆盖选图界面和结算投影。原服的发送时机和收件人、累积行为与随机触发规则仍待实帧。
