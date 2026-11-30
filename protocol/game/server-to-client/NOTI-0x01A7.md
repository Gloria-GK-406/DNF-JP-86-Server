# NOTI `0x01A7` `TIME_GATE_INFO`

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
| Type | `0x01A7` | 同上 |
| 名称 | `TIME_GATE_INFO` | upstream NotiPacketType |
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
| handler 入口 | `0x00D61B70` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01A7）

**ClientStatic / Confirmed**。RVA `0x00D88FF7–0x00D89005` 注册处理器 `0x00D61B70`。接收器读 `u8`，大于 100 返回，按当前区域 NPC `0x7F` 及类型查找到对象后，经 `0x001D0EE0` 写 `this+0x4D0`。工厂 `0x01361BF8–0x01361BFC` 构造的类型为 `CNLastMehmetNpc`，与 dev `npc.lst` 的 `the_last_mehmet.npc` 匹配。

**ClientStatic / ContentStatic**。同一 NPC 操作回执 RVA `0x010E6B7E` 用 `32030` 表示沙漏装满，客户端 `0x00D80F72` 的 `32023` 表示该服务器可接受镇魂曲区域开放任务，`0x00D80FB7` 的 `32021` 是投入时之沙的奖励提示。字段可标 0–100 公共沙漏进度 **High**，控件直接读点与显示格式未证。

**CurrentImplementation / Unknown**。主线 `9412ff7c4` 已有时空之门常规跨区和持久落点，完整跨区重登仍待验收。镇魂曲区域的 PVF 存独立任务与等级门槛，本活动无发送实现与已登记原帧，当前启用待证。

登记 A21 b1 镜像基址 `0x00400000`，SHA-256 `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`。
