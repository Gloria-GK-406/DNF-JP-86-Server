# A21 夏日海底大冒险取证

[Issue #510](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/510) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 38 项。2026-12-03 读取远端为 OPEN，无评论、登记的阻塞依赖或关联关闭 PR。任务分支 `task/a21-activity-510` 基于远端 `main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。按活动名、协议名与编号检索远端 PR、分支及本地 Git 历史，未见本活动的独立候选实现。历史合并标题中的同号 #510 属于旧参照仓的心情修复。

## A21 玩家路径

| 环节 | 证据与适用范围 |
| --- | --- |
| 入口与窗口 | **ClientStatic / Confirmed**。活动身份 `2361` 控制城镇 HUD 项 `0x465`。客户端显示分支还要求城镇状态和一个频道类型排除条件。原生窗口 `0x387` 初始化发送 `0x04DF` 动作 0。**ContentStatic / Confirmed**。dev 与 upstream-ref 都有浮潜主窗和日历资源。dev 的赛丽亚房间 `map/Common/(R)Gate_Seria.map` 摆放萌萌鲨 `20184`，NPC 声明 `[open visible event] 2361` 并指向商店 `1293`。沿城镇索引、区域地图、`(r)/(f)` 变体及单一路径导入检查到 dev 的 16 个引用该摆放的入口，upstream-ref 的 176 个可读候选地图均未命中。NPC 是兑换入口，浮潜从 HUD 开窗。见 [活动日历](../../../protocol/game/server-to-client/NOTI-0x006C.md) 和 [浮潜命令](../../../protocol/game/client-to-server/0x04DF.md)。 |
| 资格与次数 | **ClientStatic / Confirmed**。活动状态读者使用五个 i32，末位用于日志式进度显示，UI 以 6 封顶。**ContentStatic**。三张分期潜水券 `490002340–490002342` 声明各加一次浮潜、每日限用一次，物品最低使用等级为 1。**ThirdPartyReference**。第三方以账号和活动季存储，每日基础 2 次，推荐地下城通关 2、4、6 次各加 1 次，额外券补到最多 6 次。它配置的活动最低等级为 17。**Unknown**。JP86 原生准入等级、账号归属、日界与同账号切角兼容性。券的等级只约束该物品。 |
| 潜水与结果 | **ClientStatic / Confirmed**。打开窗口后，玩家进入可选择状态，从三项中点击一项会发送动作 1。三项走同一个发端，18B body 里明确赋值的动作相同。成功应答的结果槽用于客户端动画选择。当前未见独立的时长参数证据。**ContentStatic**。`event/chn_event/chn_snorkeling.evt` 有两套各四行的设备等级权重和两组各五项的奖励。两档 PVF 权重相同。每组首项为黄色珊瑚 `490002344`，数量分别为 2 和 3，其余八项为各一条海洋生物。设备等级 0 的四项权重均为 0，等级 1–4 各合计 1000。**Unknown**。结果槽、珊瑚保底和装扮分组的当期实帧，断线或关闭窗口后的确认时点。 |
| 设备升级 | **ContentStatic / Confirmed**。升级券 `490002425` 的用法是升一级，累计最多四次。`[need material]` 的黄色珊瑚 ×4 是商店兑换价。**ThirdPartyReference**。候选动作号为 154（加次数）与 155（设备升级），两项都走现有 [`0x0204`](../../../protocol/game/client-to-server/0x0204.md) 协议族。**Unknown**。这两类物品在当前 A21 上的实际动作号、扣除和界面同步。 |
| 完成、发奖和兑换 | **ContentStatic / Confirmed**。两档商店 `1293` 的货架一致，列有升级券、黄色珊瑚转换、药剂及礼盒。两档 `.evt` 均直接引用黄色珊瑚。按 `quest/quest.lst` 的名称检索「浮潜」「浮潛」「海底」「萌萌鲨」「珊瑚」未定位关联任务，额外累计目标仍需读取活动数据确认。**ThirdPartyReference**。其一次潜水同事务结算次数、结果与系统邮件，可按配置自动发累计奖。**Unknown**。当前 A21 实际到账容器、累计阈值、领奖动作及重复请求语义。 |

窗口帮助用 DSTR `0x12B9B` 显示国服历史活动日期 2016-07-14 至 2016-08-25，三个起点依次是 07-14、07-28、08-11。它提供历史运营背景，现行开放由活动身份和服务端下发数据驱动。国服体验服第三期观察记录出现白珊瑚换黄珊瑚，与当前 PVF 兑换材料相符。它只支持历史期次判断，无法裁定 JP86 运行范围。[本仓 DSTR 摘录](../../outputs/marriage-housing-20261018/a21/dstr-housing.txt#L377)、[国服体验服当期记录](https://dnf.17173.com/content/08042016/215728451_all.shtml)

**WireCaptured / ClientVerified** 待补。检索了协议样本、仓内 `protocol/patterns/data/traces`、共享 `ClientEvidence/index.md` 和 `ClientEvidence/traces`，未定位到可关联开窗、选择、到账和兑换的浮潜样本。无样本的日志检索无法证明客户端没有发送。

## 参照服务端

- **70Reference**。只读检查 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。二进制中可找到 `[bingo]` 和 GameEvent 相关字符串，`snorkel`、`skin diving`、`skin_scuba`、`summer shark` 均无命中。在台服参考 `Research/tw70-pvf-archive/Script.20130704.pvf` 的 321277 条归档目录中也未找到同名浮潜资源。台服档案 SHA-256 `7D136C6AB1D2EF67A02662C5265B9453A9EFA7EC2227F20BAF5BC93E21CC2FCF`。没有找到可对应 #510 入口、次数或结算的 70 实现。
- **ServerS4A21 / UpstreamReference**。本地 `5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `Server/DfoServer/Network/Core/PacketTypes{,A21}.cs` 登记 `SNORKELING_INFO = 0x04DF`。按符号、活动名、物品 ID 检索该提交服务端，仅找到命名，没有定位到处理器、账号进度或发奖。上游 A21 客户端内容包保留配置、窗口、NPC 与商店。其 NPC 定义没有 dev 的 `[open visible event] 2361`，所查城镇地图也没有该 NPC 实例。
- **ThirdPartyReference**。本地 `Research/third-party-s4a21-v3.3` 的版本 `2026.11.11.4`（`Server/Server.exe` SHA-256 `DA091EE559C0E615FBDDC8D9FD11BD332EBDB120F12F880959EBC766310AE701`）含一套浮潜实现。`InventoryHandler` 的 `SNORKELING_INFO` 分派与客户端动作偏移吻合。`NativeMiniGameRuntime.BuildSummer` 和 `GameEventRepository.LoadEventInfoSnapshot` 分别提供 `0x049D` 状态与 `0x006C` 扩展数据，静态读取形状可互证。`NativeMiniGameService.TrySnorkeling`、`TryUseActivityItem`、`AwardClear` 及 `SnorkelingRewardPolicy` 给出候选业务规则。它的三期映射由 `SnorkelingPhasePolicy` 检查专用 PVF 标记后启用，两档 A21 PVF 均没有该标记，dev 也没有其衍生物品 `490991100`。分期回退值、累计奖、15 天邮件有效期和装扮判定属于其实现选择，未在当前 A21 获得实机证明。

## 主线缺口与实现边界

**CurrentImplementation**。主线已有托管活动日历和原生 NPC 商店购买。现有商店内容读取器可解析萌萌鲨货架和升级券价格。[日历编码器](../../../Server/src/Dfo.Server.Protocol/Game/ManagedEvents/ManagedEventMessages.cs) 发空 extra 表，无活动 2361 声明，尚无 `0x04DF` 注册、`0x049D` 投影、浮潜进度与发奖。#371 的已合入 [PR #473](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/473) 不含浮潜道具分派，[A066/A067](../consumable-actions-371/action-matrix.md) 仍待实测。#98 是独立的竞速、追逐和海战范围，其本地 `task/a21-activity-98@f8bdc0e45` 只交付取证记录，没有需要先集成的浮潜依赖。DGN6005 也没有与 2361 或 `0x04DF` 的关联证据。

已完成原生入口、两种 CMD 动作、状态通知判型及 PVF 面向客户端的资料核对。暂缓注册活动和发奖。正式开放前仍需在正常频道确认活动时窗和期次字段能驱动原生入口，采集动作 1 与对应奖励到账，确定账号状态和当期货架边界。直接采用第三方默认值会同时决定准入、份额、季节、奖品和邮件投递，这些决定会影响玩家资产。

后续实现用 [托管活动](../../ManagedEvents.md) 承担启停、有效期和期次。浮潜领域持有账号进度、加次数和升级规则，协议切片负责 `0x04DF`、`0x049D` 与日历扩展投影。使用现有推荐地下城判定接资格计数。一次潜水的次数、结果、奖励和重试凭据应在同一玩法事务提交，再交付回执和通知。NPC 兑换继续使用已有购买路径和 PVF 价格，期次过滤按已验证的内容档决定。[实机取证与验收步骤](user-test.md)

## 隔离验证

- 在工作树独立 `artifacts/a21-activity-510/` 构建 `Tool/PvfProbe/PvfProbe.csproj`，0 警告、0 错误。只读复核两份 PVF 的哈希、活动配置、档案、物品和商店。城镇摆放扫描使用同仓 `Dfo.Pvf` 读取 `.twn` 和 `.map`，dev 为 16/180、upstream-ref 为 0/176 个可读引用候选。
- 对 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin` 做定点静态读取。镜像 SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，基址 `0x00400000`。具体 VA 等证据写在对应协议页。原版 A21 exe 身份为 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。
- dev 为 ClientStore `content:0.3.3-dev.1`，PVF SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。upstream-ref 的 PVF SHA-256 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`。
- 两档 PVF 的权重、奖励和商店关联断言，以及 18 个客户端指令断言与活动跳表检查通过。只读调用现有商店内容读取器，在 dev 与 release 上均解析出商店 1293 及其升级券兑换价。
- 既有日历与购买投影协议测试 14 通过。真实 dev PVF 的城镇与 NPC 商店测试 18 通过、1 跳过、1 失败。失败项 `The_two_sampled_npcs_resolve_their_actual_shop_pages` 的既有断言要求赛丽亚商店 15 包含 `490003532`。生产读取器与 PVF 探针均确认 dev 和 release 的该货架缺少此商品。本轮没有服务端代码改动。
