# NOTI `0x01BD` `ANSWER_REQUEST_ASSAULTERS`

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
| Type | `0x01BD` | 同上 |
| 名称 | `ANSWER_REQUEST_ASSAULTERS` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 3   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x38]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x31]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x022D1CB0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01BD）

**ClientStatic / Confirmed**。RVA `0x022D242E–0x022D2441` 注册 `0x022D1CB0`。`0x022D1D02/0x022D1D12` 读 `u16` 对方会话 UID 和 `u8` 模式，消费 3 字节。RVA `0x022D1D1A` 把 `0x0D` 分到公会决斗，其他走街决斗。关联 [NOTI `0x01BC`](NOTI-0x01BC.md#a21-静态复核s2c-noti-0x01bc) 的受邀者另用 CMD `0x000B` 给接受或拒绝。

**ClientStatic / ContentStatic**。RVA `0x022D1D27` 查角色并缓存 UID 和名字，`0x022D1D6C` 开 `0xE9`。RVA `0x010F43E0–0x010F4487` 使用日文 `0x56D6/0x56D7` 显示等待对方接受。后续本地窗另可走 `0x209` 显示拒绝。接收该通知时读到的尾值用于决斗模式，结果枚举和最终提示的原生条件待证。日文 DSTR 所在上游文件 SHA-256 `60e9857773831b341bae0d490fcaeaf0af184b9776717e2fcf293e1bc7f92f10`。

**CurrentImplementation / Unknown**。主线 `9412ff7c4` 未见本通知，归档无原帧。现行街决斗、公会决斗入口及收件角色范围待证。同号快速组队取消属于 CMD。复核登记 b1 镜像 `e5a34bbf…` 和 `dc322d8f…` 的相关窗口一致。

**CurrentImplementation（隔离候选）。** 在 `StreetAssault:InvitationProbeEnabled` 启用时，服务端先向精确选角会话 A 发送 `u16 被邀请者 UID + u8 4`，再向 B 发送 `0x01BC`。顺序用于隔离验证，原生帧序待采。[#451 流程](../../patterns/street-assault.md)
