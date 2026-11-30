# NOTI `0x010D` `REQUEST_ADD_PVP_BUDDY`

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
| Type | `0x010D` | 同上 |
| 名称 | `REQUEST_ADD_PVP_BUDDY` | upstream NotiPacketType |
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
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x158]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D7AE30` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x010D）

**ClientStatic / Confirmed**。RVA `0x00D88D0D` 注册 `0x00D7AE30`，依次读 `u8` 服务器显示索引及邀请者名字。名字由 `0x0234FCB0 → 0x0234FC10` 读取小端 4 字节长度及名字字节。`0x0124B380` 将索引加 `0x11814` 取服务器显示文案，`0x00D751C0` 把索引和名字保存给回调。

**ClientStatic / Confirmed**。RVA `0x00D7AF01` 打开 QuickConfirm `0x263`。日文资源 `0x4B32` 询问是否接受另一角色的决斗好友邀请，`0x4B39/0x4B3A` 为同意和拒绝。回调 `0x00D70E90` 接受时发送 C2S CMD `0x011F`，回送索引和重新编码的名字。拒绝时走本地清理。接收器无明确频道门，现行发起入口仍待证。

**ContentStatic / CurrentImplementation**。dev 与 upstream 的日文 `FILE/104` 文案一致，`19253/19261/19264` 指向旧统合决斗场的好友流程。本服普通好友 #60 已覆盖单向添加、删除和在场状态，现行 `d949b066c` 未见此双向邀请推送。尚无原帧能确认当前频道和触发。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`。
