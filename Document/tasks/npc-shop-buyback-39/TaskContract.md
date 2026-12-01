# #39 A21 NPC 商店回购与任选材料取证

## 范围与交付

基线 `d51f0f5b367f137ff3db275be73098bd74918fa8`，与调查时的远端 `main` 一致。以 [Issue #39](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/39) 及其 [主线交付评论](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/39#issuecomment-7240079425) 为范围来源。普通商店的[购买](../../../protocol/game/client-to-server/0x0015.md)和[装备出售](../../../protocol/game/client-to-server/0x0016.md)已有实机证据。加百利的[单人金币购买和关窗重开](../gabriel-secret-shop/user-test.md#本轮实机结果)已有实机反馈。限购、其余货币和其他加百利场景仍按父议题的验收边界跟踪。

本轮确认现行 A21 的回购入口、原始物品实例属性、价格、时效、重登行为和双向帧序。证据闭合才接入正规服务端流程。任选材料活动另查商人可达性与实际结算响应。交付限于独立工作树的证据、确证改动、自动验证和本地提交。实机窗口由用户安排。工作区根级 `Document`、`ClientEvidence` 和测试客户端链接到共享目录，本轮文档和验证产物分别写入服务端 worktree 内的 `Document/tasks/` 及 `artifacts/a21-followup-39/`。PVF 和历史证据以只读方式访问。

## 回购

| 证据来源 | 本轮结果 |
|---|---|
| `ClientStatic` | [NOTI `0x0124`](../../../protocol/game/server-to-client/NOTI-0x0124.md) 消费条目数组并复制实例相关字段。窗口创建清理该容器，接收后的窗口调用为空返回，尚缺可见列表绑定。[CMD `0x0136`](../../../protocol/game/client-to-server/0x0136.md) 含选择值与商店上下文，成功分支从本地选中行扣价并更新回复指定的背包槽。普通商店入口尚未定位能进入此确认模式的调用。 |
| `ContentStatic` | dev 和 release 的五份 `ui/itemshop/*.xui` 文件内容哈希逐一相同。普通 `itemshop.xui` 的 SHA-256 为 `134023B433845DC5E1AF27D1F4FE52B392188CFC55E7B125EC7D13DE0026D6B4`，窗口 `0x89` 对应 `secretitemshop.xui` 为 `02F0BECCF97D78F5B58DD12D5E54EBE342D6A39CBE4D44E6D99DB6998898E471`。XUI 文字扫描未命中 `redeem`、`repurchase`、`buyback`、`再購入`、`46218` 或 `B48A`。窗口可由程序创建，文字检索只约束内容层。 |
| `WireCaptured` / `ClientVerified` | 在仓库 `protocol/patterns/data/traces`、协议页所引商店档案及 ClientEvidence 的登记文本日志中，未找到可对照同一售出物品的回购列表、确认与结果原帧。现有实机证据覆盖普通买卖和加百利的限定场景。 |
| `CurrentImplementation` | [`GameSellItemCommand`](../../../Server/src/Dfo.Server.Protocol/Game/SellItem/GameSellItemCommand.cs) 在写事务调用 [`ItemSaleDomainService`](../../../Server/src/Dfo.Server.Application/Inventory/ItemSaleDomainService.cs)，扣下售出数量、增加金币，随后通过物品生命周期删除取出的物品。当前没有可回购实例记录。普通购买由 `GameBuyItemCommand` 进入 `NpcShopDomainService` 和 `NpcShopRuleService`，按货单及模板定价和发放。复用交易和物品生命周期边界可行，现有模板购买入口无法证明或还原售出实例。 |
| `Unknown` | 列表由何动作触发、进窗和发包的先后、选择值如何对应行、实际费率与价格口径、应保留的实例字段、可回购物品范围、清单容量和淘汰规则、时效及换角／重登行为。A21 DSTR 中最近 21 件的说明可指导采样。生效条件仍需原帧与实机。 |

本议题以探索文档收口。A21 原生回购入口、线序及实例、价格和生命周期规则仍未证实，服务端实现暂缓。以下实机步骤供将来重启调查时使用。

### 日服版本史

- 2011 年 5 月 25 日，日服新增 NPC 商店回购，适用于卖给 NPC 和在城镇丢弃的物品。[日服更新公告](https://arad.nexon.co.jp/news/update_view.aspx?no=1904)
- 2012 年 12 月 12 日维护清空各角色的回购清单。公告明确说明维护后新售出或在城镇丢弃的物品仍可进入清单。2014 年「大转移」同样公告初始化回购栏。[2012 年清单删除公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=3664) · [2014 年大转移公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=5221)
- 2016 年 12 月 7 日日服 Act21「自觉」上线，同日活动明确列出部分任务完成券和升级券不可在商店回购。2017 年 1 月 24 日升到 90 级的维护公告仍列出重置各角色的 NPC 商店回购清单。两条记录支持回购在 A21 时期仍存在，具体客户端入口和帧序仍需实机证据。[Act21 更新公告](https://arad.nexon.co.jp/news/update_view.aspx?no=7822) · [同日活动公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7804) · [升 90 级维护公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7905)

### 参照服务端

- `70Reference`：本地 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。使用 `llvm-nm -C` 定位符号，`llvm-objdump -d --demangle` 核对各函数。`CRedeemItem::AddRedeemList` VA `0x085F71A8` 保存 `Inven_Item` 快照，布尔参数为真时以传入金额加 1,000 为回购价，为假时固定 1,000，超过 20 条先从表头淘汰再追加。`CRedeemItem::_saveData/loadData` VA `0x085F7998/0x085F7830` 和 `DB_LoadEtc::LoadRedeemItem` VA `0x08406A6A` 有按角色的数据库保存、读取路径。所核增删和载入入口未见按到期时间淘汰。此行为只作为 70 对照。
- `70Reference`：`Dispatcher_RedeemList` VA `0x0822621C` 检查角色会话状态后直接发列表。`Send_RedeemList` VA `0x085F73EE` 发 NOTI `0x0121`，先计数，再逐行写价格和物品。`Dispatcher_Redeem` VA `0x08226250` 只从请求读取一个行字节。`CUser::Redeem_Item` VA `0x08646DF2` 校验金币与实例，入包后扣价、删回购行，成功发 CMD `0x0137` 和 `u32` 背包槽。A21 的确认请求多了 `u32` 商店上下文，回执读槽位的宽度也有变化。
- `UpstreamReference`：ServerS4A21 `5ea893b6` 的 `Network/Core/PacketTypesA21.cs` 声明 `REDEEM_LIST`、`REDEEM` 和 `VARIABLE_NEED_MATERIAL`，对应处理器与出站写法未命中。旧单体 `E:/Project/86JP` 和本地第三方 S4A21 反编译目录所核也仅见对应枚举。

静态复核使用 ClientEvidence 中 `dnf-dump-20260912-222635-726-46724` 和 `dnf-dump-20260922-194214-883-23144` 的 `DNF-memory-rva.bin`。镜像哈希及读写锚点见上述协议页。交叉引用从 `.text` 扫描 `E8/E9 rel32` 和列表对象及三字段 VA 的小端字节，命中后逐条反汇编确认。CMD `0x0135` 核对双向身份索引，并在两份 `.text` 对 `68 35 01 00 00` 候选比对 opcode 写入原语。直接引用只能证明所覆盖的寻址和构包形态。

## 独立调查，任选材料购物窗

当前两份 ClientStore 内容档案均保留活动定义。dev `content:0.3.3-dev.1` 的 SHA-256 为 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。release `content:0.3.2` 为 `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2`。用本仓 `Dfo.Pvf` 枚举两份 NPC 索引、`.map` 文件的 `[NPC]` 行、Unicode 脚本和商品的 `[variable need material]` 段。结果和计数见 [CMD `0x02ED`](../../../protocol/game/client-to-server/0x02ED.md#a21-静态复核c2s-cmd-0x02ed)。周年 NPC `374` 有定义和 139 货单，缺已证摆放。活动商店 140 声明 NPC `3069`，现行索引缺该绑定。两份档案对这两条证据一致。目前缺合法出现条件和交易后响应族。无需为验证恢复活动 NPC。

## 自动验证

在基线工作树运行 `dotnet test Server/86JP.Server.slnx --filter '(FullyQualifiedName~NpcShop|FullyQualifiedName~BuyItem|FullyQualifiedName~SellItem|FullyQualifiedName~SecretShop)' -m:3`，只读输入为 dev PVF，`TEMP`/`TMP` 指向工作树内验证目录。应用测试 75 通过，协议测试 28 通过，基础设施测试 8 通过、1 失败。

失败在 `PvfNpcShopDefinitionSourceTests.The_two_sampled_npcs_resolve_their_actual_shop_pages` 第 93 行，断言赛丽亚 15 号店出售 `490003532`。两份现行 PVF 都保留该物品定义，但实际采用的 `itemshop/(r)EquipmentShop7.shp` 五个 `[item list]` 均无此物品。release 单用例复跑同点失败。它发生于功能文件变更前，判为旧货单断言与现行内容不符，留在本轮验证记录。完整日志在工作树内 `artifacts/a21-followup-39/shop-tests.log` 和 `shop-release-assertion.log`。测试覆盖现有买卖、加百利及 PVF 读取，不构成本次回购或任选材料验收。

变更文档的 Markdown 本地链接目标和 `git diff --check` 通过。协议目录检查器报告 786 项现有对账失败，包括扫描根仅覆盖 `Dfo.Server.Protocol` 时未解析 `Dfo.Server.Data` 中的消息类型。使用同一份源码与检查器分别读基线和当前 catalog，`catalog-sync-baseline.log` 与 `catalog-sync-current.log` 的 SHA-256 一致。

## 待实机取证顺序

待用户安排测试窗口后，用 ClientStore trace 客户端和可观察原生行为的 A21 参照场景。先固定客户端和 PVF 哈希、角色及对应的测试服身份，避免在本仓尚无回购接线时把缺窗误判为原生不支持。

1. 进城打开普通 NPC 商店，记下标签、右键菜单及双向抓包。用有强化、附魔和消耗耐久的已知装备，以及一组可记录数量的普通堆叠物，记录实例属性、金币和背包槽。以不同数量或属性的实例交叉验证列表。
2. 卖出装备及部分堆叠物，记录普通出售 `CMD 0x0016` 前后原帧，检查回购入口、实际列表更新时点和重新开窗行为。若仍找不到入口，记录试过的 NPC、页面和未出现的 UI，对照客户端静态锚点。
3. 从合法回购行先取消一次，再完成一次。采集实际列表请求或推送、确认和回复，记录选中行、显示价格、扣款、目标槽、实例属性和清单移除。满包、金币不足和重复确认各记录原生提示与资产结果。
4. 留一条未回购记录，分别关窗重开、切换 NPC、换角、正常退出重登，再按可观察到的时效边界取样。需要验证容量时，在已知名单中超过 21 条，记录保留和淘汰顺序，并单独确认城镇丢弃能否入表。
5. 任选材料仅在现行合法活动商人出现后测试。记出现条件、坐标、菜单与商店 ID，以少选、足选和余额不足三种操作记录 `0x02ED` 及实际回应，核对选中槽、扣减和到账。若商人仍不可达，保留活动候选状态。
