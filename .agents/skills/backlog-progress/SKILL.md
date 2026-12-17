---
name: backlog-progress
description: >-
  Use this skill when the user asks to update or post research progress to Backlog,
  add comments or update status on a Backlog issue/ticket, check Backlog tasks,
  or summarize recent implementation changes for Backlog (e.g., "Backlogに進捗報告して",
  "チケットを更新して", "今日の作業をBacklogに記録して").
---

# Backlog 研究進捗報告スキル（公式 MCP 対応版）

Nulab公式の **Backlog MCP Server**（`backlog`）を使用して、直近の実装・検証内容から研究の進捗報告文を自動生成し、Backlog の該当課題（主に `YAMA2026-61` 配下の進行中子課題）へコメント追記・ステータス更新を行うワークフローです。

- **プロジェクトキー**: `YAMA2026`
- **親課題キー**: `YAMA2026-61`（【研究テーマ】MRを用いた積み立てNISAシミュレーター）
- **MCP 設定場所**: `C:\Users\hiiro\.gemini\config\mcp_config.json`（APIキーはプロジェクト外に隔離）

---

## 実行手順

### 1. Backlog MCP 接続確認と対象課題の特定

1. 利用可能な `backlog` MCP ツールが読み込まれていることを確認します。
   - MCP ツールが見えない場合は、ユーザーに `C:\Users\hiiro\.gemini\config\mcp_config.json` の `BACKLOG_API_KEY` 設定と、Antigravity の **Additional Options (...) > MCP Servers** からの再読み込み（または再起動）を案内します。
2. 親課題 `YAMA2026-61` の子課題一覧を `backlog` MCP の課題一覧取得ツール（`parentIssueId` 指定）で取得し、現在 `処理中` の子課題（またはユーザーが指定した課題）を特定します。
3. 対象課題の詳細および直近のコメントを取得し、前回の報告日時と内容を確認します（重複記載を防ぐため）。

---

### 2. 変更内容から進捗報告ドラフトを自動生成

前回の報告以降に行われた実装・ファイル変更（`Assets/*.cs` やビルド成果物など）や会話での議論をもとに、簡潔な Markdown 形式の進捗レポートを作成します。

```markdown
## 進捗報告 (YYYY-MM-DD)

### 実施内容
- （実装・修正・検証した内容を箇条書きで簡潔に記載）

### 主な変更ファイル・機能
- `Assets/xxx.cs`: （変更点と目的）

### 確認状況・残タスク
- （動作確認の結果、次回の予定など）
```

---

### 3. 投稿前のプレビュー確認

ユーザーが「確認なしでそのまま投稿して」と明示していない限り、以下を提示して確認を取ります：
- 投稿先の課題キー・件名
- ステータス変更の有無（変更する場合は変更前 → 変更後）
- 投稿予定のコメント本文

---

### 4. Backlog MCP による反映

承認後、`backlog` MCP のコメント追加ツール（またはステータス変更を伴う場合は課題更新ツール）を実行し、反映された課題のリンク（`https://hci-lab.backlog.com/view/<ISSUE_KEY>`）をユーザーに共有します。
