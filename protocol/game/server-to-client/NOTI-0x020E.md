# NOTI `0x020E` `DESTROY_UPGRADE_ROOM_INFO`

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
| Type | `0x020E` | 同上 |
| 名称 | `DESTROY_UPGRADE_ROOM_INFO` | upstream NotiPacketType |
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
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x80c]` |
| 2 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x808]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00E31A80` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x020E）

**ClientStatic / Confirmed**。A21 NOTI 注册 RVA `0x00E32E30–0x00E32E41` 指向 `0x00E31A80`，在 `0x00E31A9B/AA7` 读 `u16 房号 + u16 房主 UID`。若 `0x00E31AB3/AC8` 查不到房主及场景对象即返回。命中后 `0x00E31ADB/AE4/AED` 清气泡与关联房号，`0x00E31B01 → 0x00E316C0` 按房号删缓存。与[建房通知 `0x020D`](NOTI-0x020D.md) 相对。

**ClientStatic / Confirmed**。关窗还要求窗口 `0x1F` 类型匹配、管理器 `+0x28` 非零、窗口绑定的异人房主 UID 等于包内 UID。`0x00E31B9D/BB1` 关闭 `0x1F/0x98`，随后用房主名称格式化 DSTR `0xA597`。当前房状态位和房键由本人[离场 `0x020C`](NOTI-0x020C.md) 清理。若本人离场通知先到，会跳过该关窗分支。

**ServerS4A21 / CurrentImplementation**。参照端主动关房先回房主，再走与会话结束共享的移除机制，逐位观众发其本人 `0x020C` 后向同监听端口、同城同区合格会话广播 `0x020E`。本地已获取的主线 `2c83ccebc` 未见直播房接线。日服真实顺序及最终关窗、气泡结果仍须原生证据。

**CurrentImplementation（#452 任务分支）**。关房先向同区及关房前的观众投影本通知，再向观众发送本人 `0x020C`。普通换区和会话断开将关房投影排在旧区角色移除前。隔离 TCP 可验证发送顺序，原生关窗显示待复测。
