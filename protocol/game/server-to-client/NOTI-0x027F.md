# NOTI `0x027F` `EVENT_NPC_DYNAMIC_DISPLAY`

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
| Type | `0x027F` | 同上 |
| 名称 | `EVENT_NPC_DYNAMIC_DISPLAY` | upstream NotiPacketType |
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
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x1891]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x004A2900` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## 三国英豪入口的动态 NPC 参照

**ClientStatic / Confirmed**。RVA `0x004A2967` 先读一字节模式，`0x004A296C–0x004A2987` 比较模式 2 并读取一段脚本文本，随后将文本交给解析路径（`0x004A2A22`）。这是动态 NPC 投影的客户端入口。

**UpstreamReference**。第三方 v3.3 的 `KronosNpcBodyBuilder.BuildAll` 在 2311 或 2312 开放时为指定房间投影 NPC `20137`。其编码为 `u8` 模式（1 显示、2 移除）加 `u32` 长度前缀的 ASCII 脚本文本。开关变化时 `NativeActivityScheduleNotifier` 更新活动表并重新投影。

**CurrentImplementation**。首版沿托管活动日历和城镇投影下发 NPC 20137。任一功能开放则发显示模式，两者均关闭且已配置时发移除模式。GM 开关及下发正文有自动验证，原生出现、菜单切换和移除仍待实机。见 [#528 实机步骤](../../../Document/tasks/a21-activity-528/user-test.md)。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
