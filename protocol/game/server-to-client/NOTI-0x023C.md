# NOTI `0x023C` `EXPECT_PARTY_LIST`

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
| Type | `0x023C` | 同上 |
| 名称 | `EXPECT_PARTY_LIST` | upstream NotiPacketType |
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
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xd]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xf]` |
| 2 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D8B8E0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 候补名单

ClientStatic / Confirmed。客户端证据镜像同 [CMD `0x0283`](../client-to-server/0x0283.md)。
NOTI handler VA `0x0118B8E0` 用 `0x027C5230` 读 `u8 mode, u8 count`，
mode 0 先由 `0x00CBDE30` 清容器。mode 0/1 每项调用 `0x00CBE4E0` 直接追加。
mode 2 按每项 `u16 partyId` 调 `0x00CBDC70` 删除。
名单窗 `0x14` 取 `RegistWaitingList.xui`，列表路径 `0x00F88CA0 / 0x00F89520`，
其队伍联表键对应 [NOTI `0x0009`](NOTI-0x0009.md) 里的客户端队伍编号。

mode 0/1 每项如下，整数小端。空选在这里仍走固定的 `u32` 数组格式。

| 相对偏移 | 字段 | 已知关联 |
|---:|---|---|
| 0 | `u16 partyId` | 客户端队伍编号 |
| 2 | `u16 antiMagic` | 对应请求中的抗魔，字段语义 High |
| 4 | `u8 serverByte` | 语义 Unknown |
| 5 | `u8 N` | 地下城列表长度 |
| 6 | `u32 dungeonId[N]` | 与请求的地下城列表对应 |
| `6+4N` | `u8 difficulty` | 与请求难度对应 |
| `7+4N` | `u8 sameServerOnly` | 与请求复选值对应 |
| `8+4N` | `u8 extensionGate` | 非零时客户端还读两个 `u32`，语义 Unknown |

同号 [C2S CMD `0x023C`](../client-to-server/0x023C.md) 属于决斗场人数上报。
候补列表窗 `0x14` 的已定位入口来自窗口 `0x11`，当前 A21 尚无可确认的玩家打开路径。
#403 已移出当前实现范围，服务端没有接入该通知。真实通知、候补窗口重绘和原服受众为 Unknown。
见[实机与裁定](../../../Document/tasks/a21-issue-403/user-test.md)。
