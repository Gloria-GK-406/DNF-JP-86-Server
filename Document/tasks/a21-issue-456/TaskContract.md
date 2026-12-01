# #456 商城赠礼与限量活动单件购买

[GitHub Issue #456](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/456) · 基线 `main@d51f0f5b367f137ff3db275be73098bd74918fa8` · 分支 `task/a21-followup-456`

## 范围与交付

保留普通 `0x0040` 的购物车、账号限购、扣款和失败回执。核对 `0x0088` 的收件人查询和额度、`0x0040` 的赠礼结算、`0x00FC` 的活动商品来源。付费路径须有可复核的 A21 商品、线序和规则依据，验收覆盖成功、拒绝、重复确认／重送、发件方扣款及收件方资产持久化。商品个例归 [#327](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/327)。

本轮授权覆盖独立工作树内的取证、确证差额、自动验证和本地提交。实机由用户安排。本地构建、测试数据库与日志留在独立工作树，TCP 测试动态分配空闲端口。工作区根 `Document` 指向共享目录，本记录落在仓内独立的 `Document/tasks`。现行 PVF 与证据仓作为只读输入。

## 取证结果与实现门槛

| 路径 | 本轮交付 | 接入仍需的证据 |
|---|---|---|
| [CMD `0x0088`](../../../protocol/game/client-to-server/0x0088.md) | 查角色资料，已收数固定回 `0`。A21 仍用内置默认值 20 做当次确认前检查。 | 原服成功回包的显示尾字段可继续取证。 |
| [CMD `0x0040`](../../../protocol/game/client-to-server/0x0040.md#456-赠礼购物车clientstatic) | 赠礼扣款和邮件领取通过 A21 实测。同一连接的原帧重送有自动回归。 | 双向原始帧、重登及跨连接下的原生订单标识待取证。 |
| [CMD `0x00FC`](../../../protocol/game/client-to-server/0x00FC.md) | 已确认商品记录的分流条件和请求、回执读取。70 参照指向独立限量活动货单。 | 当前 A21 可达的活动配置、可见商品及双向交易帧，尤其是商品记录 `+0x68` 的赋值来源。 |

主线 `656c2057b` 已有普通限购结算，`d51f0f5b3` 包含 [100902 更名卡的实机验收](../a21-issue-405/user-test.md#2026-11-29-商城卡购买及改名实机通过)。

原生证据以协议页列出的 A21 镜像及现行 dev PVF 为准。仓内 samples 与 `ClientEvidence/traces` 已归档的文本索引中，本次只定位到普通 `0x0040` 的既有样本，未定位到本任务新增路径的原生双向帧。ServerS4A21、`E:/Project/86JP` 与第三方 v3.3 的 `0x0088`、`0x00FC` 查到枚举，商城业务对照仅支持已有普通购买路径。70 参照使用 `E:/Project/DNF/Research/1995chen-dnf/build/dnf_data/home/template/init/df_game_r`，SHA-256 `DD0AE672B1DCE3FF9C6C403BEAEC71B3EF666B14DEB567D4CAB0DA99D8711F9E`。其角色查询、邮箱发放和限量货单仅供对照，未据此定义 A21 服务端规则。

## 赠礼邮件接入方案

**本服决定（2026-12-01）**。服务端不实施商城赠礼月限额，`0x0088` 的已收件数固定回 `0`，也不记录收送计数或执行月初重置。A21 在查询成功后用内置默认值 20 减去回包中的已收数，再比较本次拟赠数。固定回 `0` 让客户端每次查询都按完整额度计算，单次操作仍受客户端检查。早期日服公告按收件账号计数，70 参照按 `m_id` 查收礼数及月份，A21 正式服的计数主体、月界和入账规则仍未确认。[A21 取证](../../../protocol/game/client-to-server/0x0088.md#同号-cmd-应答与确认条件) · [Nexon 发布稿](https://www.4gamer.net/games/030/G003013/20110127041/)

- 在 `0x0040` 的写事务内按角色名重验有效收件人、不同账号和 PVF 禁赠规则，再按商城报价扣款。物品记录、邮件及 `MailCreated` 与扣款一起提交。收件人在线时复用邮件提醒 `NOTI 0x0063`。发送端复用现有购买回执和钱包同步。A21 已实测成交和领取，双向回执原始帧仍待归档。
- 商城规则服务以购买角色名生成 PVF 正文模板「是[%s]送来的礼物」，并给出 30 天保留期及每封至多 10 个附件。邮箱按规则接管商品附件、写入邮件和记录送达事件。普通邮件继续应用已有的附件所有权校验。
- 赠礼请求在进入事务前拦同一连接上序号未推进的帧。下一有效序号可再次买相同商品。客户端重新发起的请求如果使用新序号，会按新交易处理，跨重连同样缺少可确认原订单的标识。

实机要记录赠礼 `0x0040` 及序号、付款后发送端提示、收件提醒和领取帧。发送、领取和重登后分别对账首笔扣款、附件及实际资产。

## 自动验证

赠礼结算使用独立 SQLite 夹具验证。现行 dev PVF 的 `630020` 成交并写入装扮附件，禁赠表中的 `105016` 和 `100902` 由内容源识别。合成购物车覆盖同一帧重送、有效新序号购买相同商品、余额不足、自身、同账号、不存在名称和限期装扮。第二件附件写入故障后，钱包、物品和邮箱全部回滚，移除故障后可重新成交。永久装扮领取后保持属性和期限。同月完成 22 个商品条目的发放后，`0x0088` 已收数仍为 `0`。

定向筛选 `FullyQualifiedName~CeraShop|FullyQualifiedName~CeraCargoCapacityRefresh|FullyQualifiedName~Mailbox|FullyQualifiedName~CommandHandlerArchitectureTests|FullyQualifiedName~ProtocolCommandRegistration`，305 项通过，包含隔离 TCP 用例。最终运行日志位于 `artifacts/issue-456/gift-settlement/recheck/run.log`。

PR 前变基到 `main@adaf0c382`，两处冲突只涉及协议目录和待办文档。用同一筛选运行 `dotnet test Server/86JP.Server.slnx --no-restore -c Release`，305 项通过，日志位于 `artifacts/issue-456/pr-preflight/test.log`。

2026-12-01 赠礼解包回归在原 decoder 下因提前拒绝失败，接入后验证通过。定向筛选 `FullyQualifiedName~CeraShop|FullyQualifiedName~CeraCargoCapacityRefresh|FullyQualifiedName~Mailbox` 运行解决方案，共 237 项通过，包含普通与赠礼的完整及截断正文、同一合成赠礼帧两次均不扣款、不发信，随后可正常购买，以及现有邮箱装填和领取逻辑。应用项目的 `CommandHandlerArchitectureTests|ProtocolCommandRegistration` 筛选另通过 58 项。日志在 `artifacts/issue-456/gift-mail/`。本轮无成功赠礼实机样本。

使用 .NET SDK 10.0.302，`PVF_ARCHIVE_PATH` 指向 ClientStore dev 的 `Script.pvf`，`TEMP` 与 `TMP` 指向任务目录。运行以下定向套件，应用、协议、持久化和内容源共 147 项通过。TCP 1 项隔离复跑通过，合计 148 项。

```powershell
dotnet test Server/86JP.Server.slnx --filter 'FullyQualifiedName~CeraShop|FullyQualifiedName~CeraCargoCapacityRefresh'
dotnet test Server/tests/Dfo.Server.Networking.Tests/Dfo.Server.Networking.Tests.csproj --no-build --filter 'FullyQualifiedName~CeraShopPurchaseIntegrationTests'
```

新增回归使用**合成**赠礼购物车正文，经已选角色的已登记 decoder 和分发器发送并重送。两次均返回错误 1，资产快照相同，随后普通交易成功，钱包正确扣除一次。既有测试覆盖普通购买、限购、余额不足、容量不足及事务回滚。初次基线 147 项全部通过，加入回归后的整套运行中 TCP 在 `TestInfrastructure.Dispose()` 删除临时 `test.db` 时出现文件占用，单项目用独立临时目录复跑通过。未定位临时文件句柄持有方。完整日志在本工作树 `artifacts/issue-456/cera-tests.log`、`cera-tests-final.log` 和 `cera-tcp-rerun.log`。

协议目录检查器报告 786 个基线问题，主要是解析不了 `ClientMessageType` 登记。基线与当前目录的协议身份集合相同，本地链接检查均通过，检查器输入的服务端源码与覆盖表无差异。原始输出留在 `artifacts/issue-456/protocol-sync.log`。

## A21 实机结果与余项

2026-12-01 已完成普通购买对账并采集两帧原生收件人查询。赠礼结算在隔离服 `68caed52c` 经用户验收，核对商品 `635020` 扣款 2,640 点券，收件角色成功领取装扮 `413560012`。[实机记录和剩余范围](user-test.md)

赠礼成功及领取已通过。双向原始帧、重送和拒绝场景的实机证据可按下列步骤补充。`0x00FC` 继续取证。

1. 在具备原生赠礼能力的隔离服，用发件角色 A、另账号角色 B 和同账号另一角色。先记录当前 PVF 哈希和可见商品。以 `630020` 作赠礼入口候选，`105016` 作禁赠表对照。保存按钮状态及实际配置。
2. 依次查不存在名、自己、同账号角色和 B，记录 `0x0088` 双向正文及界面。购物车结算应拒绝给同账号角色付款。
3. 给 B 赠送一次 `630020`，再测余额不足、取消和重复确认。保存完整 `0x0040`、钱包及收件端帧，记录邮箱发件人、正文、领取与重登后的装扮。比较原帧重送与主动再次下单，按事件对账余额和交付次数。
4. 另取启用限量活动的 A21 商品列表和开售配置，抓商品出现、确认、售罄／停售和失败回执。并行观察一个普通 PVF 限购商品，核对 `0x00FC` 与 `0x0040` 的分流及独立投影。
