# NOTI `0x016D` `GROUP_MEMBER_LIST`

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
| Type | `0x016D` | 同上 |
| 名称 | `GROUP_MEMBER_LIST` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 5   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |
| 4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x131]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x020EBDF0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x016D）

**ClientStatic / Confirmed**。RVA `0x020EC3BD–0x020EC3CE` 注册 `0x020EBDF0`。正文为 `u32 conversationId + u8 count + count×DSTR`，RVA `0x020EBE98/0x020EBEA6` 读头，`0x020EBED7` 逐名。名字长度 1–127 时读取对应字节。空表在 `0x020EBEBA` 跳至清理返回，不查窗或改名单。

**ClientStatic / Confirmed**。非空时 `0x020EC29B–0x020EC2AA` 以首名及常量 0 调 `0x020E9180`，工厂请求类型 `0x2D` 的窗口，成功把首名写初始参数 `window+0x184` 并挂入容器。`0x020EC2BE → 0x020F0FA0` 清名单 `+0x234` 后按源顺序逐项加入全部名字，包含首名。`0x020EC2CC` 写会话 ID，再刷新显示。[NOTI `0x016B`](NOTI-0x016B.md#a21-静态复核s2c-noti-0x016b) 和 [NOTI `0x016C`](NOTI-0x016C.md#a21-静态复核s2c-noti-0x016c) 则查既有窗口并追加。

**CurrentImplementation / Unknown**。主线 `09a20f6ad` 增加了物品链接，聊天会话仍固定 First/Second，未实现多人邀请与名单发送。此通知和同号公会待审查询 CMD 独立，按同一多人会话缺口验收，现无三端原帧。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `9377c89c378751dd49d8b34de71281b0885e3bea6b2b00ba7859e30d9c2c0584`。
