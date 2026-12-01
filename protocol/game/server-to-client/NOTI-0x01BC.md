# NOTI `0x01BC` `REQUEST_ASSAULT`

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
| Type | `0x01BC` | 同上 |
| 名称 | `REQUEST_ASSAULT` | upstream NotiPacketType |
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
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x3c]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x31]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x022D1DC0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01BC）

**ClientStatic / Confirmed**。RVA `0x022D2416–0x022D2429` 注册 `0x022D1DC0`。`0x022D1E06/0x022D1E16` 读 `u16` 邀请者会话 UID 和 `u8` 子类型，客户端消费 3 字节。`0x0D` 为公会决斗，其他走街决斗界面，已核原生发送明确写 `4/13`。`0x022D1E2B` 查姓名，`0x022D203C` 存 UID，`0x022D2054` 开窗 `0xE8`。RVA `0x010F3144–0x010F31A6` 分别取日文 `0x56D8/0x56D9`「街決闘」或 `0xC02F/0xC02E`「ギルド決闘」，有接受询问和等待队长两套文案。

**ClientStatic / Confirmed**。`0x022D041B–0x022D045D` 发起用 CMD `0x000A`，写目标 UID、子类型和零。接收者在 `0x010F2FE0/0x010F3080` 以 CMD `0x000B` 带邀请 UID、子类型及 `1/0` 回答，`0x022D1FD7` 还有忙碌场景自动拒绝。日文资源 `FILE/104/1042` 所在 DSTR SHA-256 `da151f228267746221f13f598a388479266a8abf21a0ab542e62753eb5df43d7`。

**CurrentImplementation / Unknown**。主线 `9412ff7c4` 未找到该生产者，归档无原帧。两种日服开放入口、合法触发与实际帧序未知，同号普通 CMD 独立。登记两份 b1 镜像基址 `0x00400000`，相关窗口一致，SHA-256 `e5a34bbfcf5f7da99a71cbe6c4a7d10dd8ed700c68059f2c7ddafa3f141c0ee8`、`dc322d8fb2a8a33fce31065ceeac5801ed854f34409190fe257aacf2663306e9`。

**CurrentImplementation（隔离候选）/ ClientVerified（B 弹窗）。** 在 `StreetAssault:InvitationProbeEnabled` 启用时，服务端向精确选角会话 B 发送 `u16 邀请者 UID + u8 4`。2026-12-01 用户确认 B 出现该邀请窗，拒绝和接受均触发回调。原生服务端帧序待采。[#451 流程](../../patterns/street-assault.md)
