# #456 商城赠礼与限量活动单件购买

[GitHub Issue #456](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/456) · 基线 `main@d51f0f5b367f137ff3db275be73098bd74918fa8` · 分支 `task/a21-followup-456`

## 范围与交付

保留普通 `0x0040` 的购物车、账号限购、扣款和失败回执。核对 `0x0088` 的收件人查询和额度、`0x0040` 的赠礼结算、`0x00FC` 的活动商品来源。付费路径须有可复核的 A21 商品、线序和规则依据，验收覆盖成功、拒绝、重复确认／重送、发件方扣款及收件方资产持久化。商品个例归 [#327](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/327)。

本轮授权覆盖独立工作树内的取证、确证差额、自动验证和本地提交。实机由用户安排。本地构建、测试数据库与日志留在独立工作树，TCP 测试动态分配空闲端口。工作区根 `Document` 指向共享目录，本记录落在仓内独立的 `Document/tasks`。现行 PVF 与证据仓作为只读输入。

## 取证结果与实现门槛

| 路径 | 本轮交付 | 接入仍需的证据 |
|---|---|---|
| [CMD `0x0088`](../../../protocol/game/client-to-server/0x0088.md) | 已确认 A21 收件人名请求、成功与错误读取，以及 20 个的客户端默认月额度。 | 原服的成功回包，确认尾字段、同账号角色处理、额度统计主体和月界口径。 |
| [CMD `0x0040`](../../../protocol/game/client-to-server/0x0040.md#456-赠礼购物车clientstatic) | 已确认赠礼名字入包位置，核对现行 PVF 禁赠表和货品候选。为当前赠礼拒绝补测试。 | 可赠商品经过原生确认的成功／拒绝帧，原生扣款和交付帧，以及同一次确认重送与主动再次购买的区分依据。 |
| [CMD `0x00FC`](../../../protocol/game/client-to-server/0x00FC.md) | 已确认商品记录的分流条件和请求、回执读取。70 参照指向独立限量活动货单。 | 当前 A21 可达的活动配置、可见商品及双向交易帧，尤其是商品记录 `+0x68` 的赋值来源。 |

上述门槛涉及资产结算，本轮成果为协议证据和拒绝回归，赠礼查询、购买及 `0x00FC` 的运行时接入待补证据。主线 `656c2057b` 已有普通限购结算，`d51f0f5b3` 包含 [100902 更名卡的实机验收](../a21-issue-405/user-test.md#2026-11-29-商城卡购买及改名实机通过)。现有 `CeraShopDomainService` 与钱包、限购、邮件域可作为后续接入的复用点。确认交付规则后应在同一事务重验商品、有效收件人、额度和付款，再持久发货与重复保护，提交后才发送双方投影。

原生证据以协议页列出的 A21 镜像及现行 dev PVF 为准。仓内 samples 与 `ClientEvidence/traces` 已归档的文本索引中，本次只定位到普通 `0x0040` 的既有样本，未定位到本任务新增路径的原生双向帧。ServerS4A21、`E:/Project/86JP` 与第三方 v3.3 的 `0x0088`、`0x00FC` 查到枚举，商城业务对照仅支持已有普通购买路径。70 参照使用 `E:/Project/DNF/Research/1995chen-dnf/build/dnf_data/home/template/init/df_game_r`，SHA-256 `DD0AE672B1DCE3FF9C6C403BEAEC71B3EF666B14DEB567D4CAB0DA99D8711F9E`。其角色查询、邮箱发放和限量货单仅供对照，未据此定义 A21 服务端规则。

## 自动验证

使用 .NET SDK 10.0.302，`PVF_ARCHIVE_PATH` 指向 ClientStore dev 的 `Script.pvf`，`TEMP` 与 `TMP` 指向任务目录。运行以下定向套件，应用、协议、持久化和内容源共 147 项通过。TCP 1 项隔离复跑通过，合计 148 项。

```powershell
dotnet test Server/86JP.Server.slnx --filter 'FullyQualifiedName~CeraShop|FullyQualifiedName~CeraCargoCapacityRefresh'
dotnet test Server/tests/Dfo.Server.Networking.Tests/Dfo.Server.Networking.Tests.csproj --no-build --filter 'FullyQualifiedName~CeraShopPurchaseIntegrationTests'
```

新增回归使用**合成**赠礼购物车正文，经已选角色的已登记 decoder 和分发器发送并重送。两次均返回错误 1，资产快照相同，随后普通交易成功，钱包正确扣除一次。既有测试覆盖普通购买、限购、余额不足、容量不足及事务回滚。初次基线 147 项全部通过，加入回归后的整套运行中 TCP 在 `TestInfrastructure.Dispose()` 删除临时 `test.db` 时出现文件占用，单项目用独立临时目录复跑通过。未定位临时文件句柄持有方。完整日志在本工作树 `artifacts/issue-456/cera-tests.log`、`cera-tests-final.log` 和 `cera-tcp-rerun.log`。

协议目录检查器报告 786 个基线问题，主要是解析不了 `ClientMessageType` 登记。基线与当前目录的协议身份集合相同，本地链接检查均通过，检查器输入的服务端源码与覆盖表无差异。原始输出留在 `artifacts/issue-456/protocol-sync.log`。

## 待安排的 A21 实机取证

2026-12-01 已完成普通购买对账并采集两帧原生收件人查询。已发现名称检查停在未登记的 `0x0088`。[实机记录和剩余范围](user-test.md)

后续按用户明确要求先实现 `0x0088` 名称检查。验收对象为有效角色资料、自身或不存在的名称提示、查询后可继续操作。月度统计规则、付款、交付、重复结算和 `0x00FC` 继续按原门槛取证。

1. 在具备原生赠礼能力的隔离服，用发件角色 A、另账号角色 B 和同账号另一角色。先记录当前 PVF 哈希和可见商品。以 `630020` 作赠礼入口候选，`105016` 作禁赠表对照。保存按钮状态及实际配置。
2. 依次查不存在名、自己、同账号角色和 B，记录 `0x0088` 双向正文及界面。用同账号两个收件角色与隔离服的月界前后测试，判定计数归属和重置时点。覆盖额度用尽与本次赠送量超过余量的提示。
3. 对有效收件人完成一次赠礼，再测余额不足、取消和重复确认。保存完整 `0x0040`、钱包及收件端帧，记录实际交付容器或邮件、领取与重登后的资产。比较同一确认重送与主动再次下单；按事件对账余额、收礼计数和交付次数。
4. 另取启用限量活动的 A21 商品列表和开售配置，抓商品出现、确认、售罄／停售和失败回执。并行观察一个普通 PVF 限购商品，核对 `0x00FC` 与 `0x0040` 的分流及独立投影。
