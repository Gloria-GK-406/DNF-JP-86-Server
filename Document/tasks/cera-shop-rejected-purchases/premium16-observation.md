# 挑战者包裹（premium 16）观察记录

2026-12-12，隔离服 0.3.5，提交 5d67b6932。**权益 16 尚未实现，决定从 PVF 撤下，暂停后续实机调查。** 疲劳扣除由服务端结算。浮条、期限和优惠列表只能说明客户端展示情况。

## 静态证据

- **ContentStatic / Confirmed**。dev PVF 的 `etc/premiumlist_new.etc` 将物品 29 关联到 type 16，有 `[unlimit fatigue] 1`、`[term] 30`、`[expire time] 1189198800`。30 天与固定截止时间的优先级未知。直接发背包物品与登记权益是两种操作。
- **ContentStatic / Confirmed**。`etc/premiumserviceeffect.etc` 将 16 和 56 都映射到主图 20、19。Client-29 的 `sprite_interface.NPK` 内 `sprite/interface/premiumservice.img` 为 v2，共 61 帧。第 19 帧（从 0 起，297×70）文字为「黑钻奖励」「疲劳值奖励、经验奖励」，20 帧为 490×154。画面文案不能用作服务端奖励证据。
- **ClientStatic / High**。A21 b1 DC322D8F，以下均为 VA。选角成功处理 0x0111127D、0x01111292 设置按类型索引的启用状态与期限。0x014D68DE 的计数表包含 16，排除 56。0x014D608F、0x014D60A1 查两张主图。0x014D6955 调 0x014D5C30，16 走 0x014D5CF8 的通用期限格式化，0x014D5E7D 交给聊天消息路径。0x0163CECA 引用中文 dstr 2125「挑战者包裹」。预期系统消息名称与浮条图片标题可能不同，是否实际显示、重复、常驻待实机。
- **CurrentImplementation**。有效 type 16 可以进入普通选角权益列表，独立于魔王八槽。当前免扣查询只传时间，不带账号，测试不能保证免扣。客户端 0x019DE152 对 16 的判断不能证明服务端免扣。

## 对照条件

账号 1123（4）角色 1123（2），原有 22、27、84、97、580–587，配置开启黑钻 56。19:41:42（北京时间）对隔离库做 SQLite 一致备份后仅增加 16，截止 2027-01-11 19:41:42。操作前后疲劳记录前两项均为 57。此为测试期限，未走商城购买。原环境未加载 NetworkHook，不能标为 WireCaptured。

## 第一轮实机结果与优惠列表

- **ClientVerified，用户截图与口述**。回选进入 1123，浮条从上到下可见黑钻奖励、霸王之契约、达人之契约、黑钻奖励、魔王之契约、成长之契约。用户未观察到其他特殊变化，并反馈优惠列表中没有挑战者。第二张截图展示第一个「优惠」页上部。第一条与第二条黑钻分别对应 16、56 的判断来自类型顺序和资源映射，未做逐项关闭对照。系统聊天未确认，首房扣点见下。
- **ClientStatic / High**。VA 0x015C4AF0 优先读取 Etc/TimeLimitedItemsList_cn.etc，读取失败才在 0x015C4B0D 尝试通用表。0x015C1885–0x015C1CCF 的名称映射中有魔王八项、达人、霸王、成长、晶等，未见挑战者或无限疲劳专用键。
- **ContentStatic / Confirmed**。dev 中文表 tab 0 配置魔王八项，tab 1 配置达人、遗忘、霸王、拍卖行优惠、成长、晶。两表均未列挑战者。通用表的 FATIGUESPEEDUPCONTRACT_BASE 是疲劳加速契约，不能替代无限疲劳。列表缺项不能证明普通权益未下发。

## 疲劳首房对照

19:50:09，角色 2 进入循环任务 15094 的光之舞会（194），首房 (0,0)。用户报告客户端为 187。隔离库同一时刻写入 used=1、consumed_today=1。先前 57 的更新时间是 12 月 11 日 00:02:24，已过每日重置点，CharacterFatigueDomainService.Current 按 0 起算。基础 156 加黑钻 32，剩余 187 与账本相符。权益 16 生效期内服务端仍扣了首房 1 点。尚未据此确认换房扣点或客户端本地预测。
## PVF 修订与验证

从 ClientStore 的 content:0.3.3-dev.1 派生 content:0.3.3-dev.1-cera-no16.1，挂载到独立通道 cera-no16。原档和在用客户端保持原状。修订版 SHA-256 为 B2F87E5B6713BE40F5B5CC837DA90D753F712AD87A76106C85A73FC05AD6AA81。

- 运行 `dotnet run --project Tool/PvfRemoveChallengerPremium -- <原档路径> <新档路径>`。共修改 14 个条目。删除 etc 下 premiumlist_new、premiumlist、(r)premiumlist 三份表中的 type 16 和 premiumserviceeffect 中的对应浮条配置。保留黑钻 56 的共用图和拍卖行权益 29。
- 从海之勇者 3604–3613 的十份 seahero 礼包中各移除物品 29 × 1。其他固定奖励、五选一称号与售价不变。保留物品 29 原型以便旧邮件和背包仍能解析。此次不修改已有物品或测试库手工登记的权益。
- 用修订版作为 PVF_ARCHIVE_PATH，在同一服务端版本下逐行对比 37,204 条商品，只有上述十条变化，自购拒绝从 26 降至 16。应用层 134 项通过，含[全目录检查](../../../.rks-agent/tasks/cera-shop-rejected-purchases/verification/support/ZzCeraShopCatalogAudit.cs.txt)和[十款模拟购买](verification/SeaHeroCeraShopTests.cs.txt)。复跑时将两份 .cs.txt 临时复制到 Dfo.Server.Application.Tests/Inventory 并去掉 .txt 后缀，按 CeraShop 筛选。每款选首个称号，扣 8,800 点券，核对雷米、藏宝图和称号，未发物品 29 或权益 16。修订版未做客户端实购。
- 基础设施相关测试 57 项通过、1 项失败。PvfPremiumDurationTests 第 34 行的成长契约经验加成期望 0.2，原档与修订版均读到 2。本次未改该配置。
