# NOTI `0x041D` `UPDATE_PVP_SEASON2`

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
| Type | `0x041D` | 同上 |
| 名称 | `UPDATE_PVP_SEASON2` | upstream NotiPacketType |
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
| 0 | 4 | `bytes` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D62700` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核

**ClientStatic / Confirmed**。内存镜像 `C85A7AE834F6FC32F5AF69026690908D6A0D15C80F9DEAAEB91AE8D3AA3C9BBB` 的 RVA `0x00D62700–0x00D6274B` 仅在 `0x00D62711` 将 4 字节复制到 `[ebp-4]`。后续路径不使用该槽，`0x00D62728–0x00D62743` 固定取 DSTR `0x1166F` 并提交显示。该 handler 没有列表条目读取、赛季字段写入或评级刷新。

**ClientStatic / Confirmed**。dev `dstr.dat` 的 `FILE/102` 该条为「已领取奖励」，`FILE/104` 同号保留中文占位乱码，`FILE/106` 为韩文领取完成提示。dev 资源 SHA-256 `DA151F228267746221F13F598A388479266A8ABF21A0AB542E62753EB5DF43D7`。这条文案只支持领奖提示用途。近期触发、4 字节原始值和与 `0x02A4` 的关联仍是 **Unknown**。

**CurrentImplementation**。主线 `d51f0f5b3` 未注册该消息。普查名 `UPDATE_PVP_SEASON2` 来自参照枚举。 [待采步骤](../../../Document/tasks/a21-followup-83/TaskContract.md)
