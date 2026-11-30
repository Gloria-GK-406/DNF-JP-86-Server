# #371 后续取证与结算补缺

基线 `d51f0f5b367f137ff3db275be73098bd74918fa8`，分支 `task/a21-followup-371`。范围以 [Issue #371](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/371)、[更新评论](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/371#issuecomment-7004229011)、[PR #385](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/385) 和 [逐动作矩阵](action-matrix.md) 为准。

- 优先复核现行可得的物品、A21 原生动作和已有领域服务。三者明确且关键规则有依据时接入，验证扣量、资产变化、拒绝和重放。证据欠缺时记录到对应矩阵行，附可复核依据和所需样本。
- 已合入的功能复跑相关自动化。补齐 `0x0204` 有效请求被拒绝时的槽内物品和动作号诊断，检查失败 ACK 和资产保持。
- `[need material]` 用于商店兑换。右键扣额外材料须有独立使用规则。故事簿 #35、宠物进化链 #57、专用 CMD #372、强化扩容 #373 和通用 `0x002C` #374 继续由各自任务跟踪。
- 在独立服务端 Git 工作树内写入和提交，测试输出与临时数据库放在本工作树的 `artifacts/issue-371-a21` 下。根目录 `Document` 和 `ClientEvidence` 指向共享目录，作为只读输入。实机留待安排。交付本地提交、验证结果和后续采样步骤。
