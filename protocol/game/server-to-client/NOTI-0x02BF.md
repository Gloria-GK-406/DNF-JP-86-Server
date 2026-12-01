# NOTI `0x02BF` `STORY_BOOK_INFO`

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
| Type | `0x02BF` | 同上 |
| 名称 | `STORY_BOOK_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 4 + n×48   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x44]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 48 | `bytes` | unknown | — | 接收指令，取自 `[ebp - 0x40]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D62F00` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 完整读取路径

**ClientStatic / Confirmed**。原生 handler `0x00D62F00` 在 `0x00D62F2E` 读 `u32` 记录数，
在 `0x00D62F49` 清除旧记录，再在 `0x00D62F63` 循环读取 48B 记录，交给 `0x00A6EF50`
处理。循环完毕已无取字段分支。零记录同样会清除缓存。包体为 `4 + 48 × n`，语义是整表替换。

| 记录内偏移 | 大小 | A21 消费证据 |
|---:|---:|---|
| 0 | 1 | `0x00A6F006` 取状态字节。任务完成应答调用 `0x00A62B60` 对已有章节写入 `1`，`0x00A62B55` 读取同一状态字节。 |
| 1 | 3 | `0x00A6EF50` 不取值。 |
| 4 | 4 | `0x00A6EF73` 读章节任务 ID，用作客户端记录的查找键。 |
| 8 | 1 | `0x00A6F04D` 取单字节。第三方命名为职业，原生显示含义待差分。 |
| 9 | 3 | `0x00A6EF50` 不取值。 |
| 12 | 4 | `0x00A6F050` 复制的 dword，业务含义 Unknown。 |
| 16 | 32 | `0x00A6F040` 起按 NUL 结尾复制。字符串内容及编码待实机差分。 |

静态输入为 `ClientEvidence/binaries/DNF.unpacked-b1-full-e5a34bbf.exe`，SHA-256
`E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`。地址记为 RVA。

## 参照线证与当前边界

- **UpstreamReference / Hypothesis**。ServerS4A21 的 `NewCharacterInitSequence` 在末个 `TITLE_BOOK_LIST`
  后、`0x0167` 前插入本通知。`StoryBookInfoBodyBuilder` 与 `StoryBookInfoReplaySelfTest` 转录的
  全完成样本共 45 条，章节 `3100..3144`，body 2164B，包长 2179B。按转录重建的 body SHA-256 为
  `AC73232EF753FF3BF8AC7CA65C8A1C30C87FEB1B5A69D75C44A1988EDBC64DE1`。每条记录的状态为 `1`，
  偏移 8 为 `1`，偏移 12 的前六字节 `BD C7 C9 AB C3 FB` 可按 GBK 解为「角色名」。[回放来源](https://gitgud.io/rewio/ServerS4A21/-/commit/cc26278a6cf672d9f6076fde1ab7cd9f3ca4cd)
- **ThirdPartyReference / Hypothesis**。S4A21 v3.3 反编译的同名 builder 使用状态 `0/1` 并将 UTF-8 角色名置于偏移 16，偏移 12 固定为零。
  该实现和上游回放在字符串起点上有差异。A21 静态证明偏移 16 是 C 字符串，偏移 12 独立复制。全开回放无法裁定真实角色名编码和偏移 12 的值。
- **Unknown**。尚缺原版服务端的空簿、进行中、完成及切角色的原始出站差分。`20260826` 参照服备份的 `packet_log.txt` 中可见 `0x0167`，未发现 `0x02BF`。选角插入点来自上游发送代码。
- **CurrentImplementation（#35 修订候选）**。普通频道选角在称号簿后发整表，章节确认接取、完成、放弃和用书同帧重放刷新。条目来源是同账号角色任务日志，状态 0 为进行中、1 为完成，空表用四字节零。候选使用偏移 8 的基础职业、偏移 12 的零值和偏移 16 的 UTF-8 角色名。偏移 8、12 和角色名的实际显示语义待原生确认。
- **ClientVerified / RuntimeLog（2026-12-01，章节 3104）**。A21 接取后可读并完成。修订候选在接取 ACK、库存之后发本通知，完成后再次发整表。证据是玩家反馈、服务端发送日志和库存／完成标志对账。[验收记录](../../../Document/tasks/a21-issue-35/TaskContract.md#自动验证与待实机顺序)
- **ClientVerified / TCP（同账号切角及重新登录）**。角色 A 完成 3104 后，角色 B 收到共享状态，A21 在本地拦截 B 的重复用书。重新登录候选服的 TCP 探针从 A、B 均解出完成条目 3104 和发起人 `Story35A`，异账号收到空表。A21 实机还完成了 3100、3101，服务端相应发出两条及三条的整表。客户端角色文本的精确显示仍待取证。
