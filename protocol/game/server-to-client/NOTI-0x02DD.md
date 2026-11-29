# NOTI `0x02DD` `CHARAC_NAME_CHANGE_LOG`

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
| Type | `0x02DD` | 同上 |
| 名称 | `CHARAC_NAME_CHANGE_LOG` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1 + n×5   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x135]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x136]` |
| &nbsp;&nbsp;↳&nbsp;1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x148]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00672C80` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02DD）

**ClientStatic / Confirmed**。RVA `0x00672CF0/0x00672D2F/0x00672D3B` 读 `u8 n + n × (u8 worldCode,i32 changedAt)`，正文 `1+5n`。回调先清列表，零条也刷新已开窗。区服经 `0x0124B380` 查 DSTR `0x11814+worldCode`，开发中文资源中 `1/2` 为广东1／北京1。时间经本地时间转换显示为年月日。正文无目标 ID，也无新旧名称。

**ClientStatic / Confirmed**。RVA `0x006738C0` 初始化 `UI/CharacterInfoWindow/namehistory.xui`，`0x00673A69` 注册本通知。行渲染 `0x00673490–0x006736C6` 绑定日期、区服、姓名，本路径把姓名栏置空。同频道分支 `0x00671C4A–0x00671CC4` 发 [CMD `0x0008`](../client-to-server/0x0008.md) 的 `u16 target + u8 5`。跨频道另有 `0x0331/1` 和 [NOTI `0x02F1`](NOTI-0x02F1.md)。ServerS4A21 对有效同频道目标只向请求者发空表，实际日服受众待证。

**CurrentImplementation**。已获取主线 `8bc0f5a7b` 的 [PR #435](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/435) 已交付改名与历史写入，普通卡切回角色有 A21 记录。目前本履历查询未接，GET_USERINFO 只见模式 `2/3`。已存历史包含旧名与时间，区服来源及纳入事件范围待实机。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
