# 不変条件と採用済み設計判断

- **Git CLI を操作の正本にする。** GUI は Git の結果と終了状態に従う。Git の導入やバージョン差への対応が必要になる一方、既存の認証・リポジトリ設定を利用できる。
- **表示を切り替えても VM の状態を保持する。** View の生成・再利用は ContentControl に任せ、上流と整合する構造を使う。全 View の常駐キャッシュに伴うレイアウト問題を避ける代わりに、保持すべき状態は VM 側が担う。同型 VM 間では View が再利用されるため、DataContext 変更で VM のイベント購読を付け替える。
- **SSH 鍵選択と引数の引用を分離する。** リモート個別 → グローバル → ssh-agent/config の順に解決する。旧 `__NONE__` 値の明示的なフォールバック拒否は読み取り互換として保持する。SSH のシェル用引用と Git 引数用の引用は別の処理である。
- **プロセスの中断を共通化する。** `Native.CommandCancellation` が OS 差を吸収し、キャンセル済みの結果は成功として扱わない。検証手順は [git-command-layer.md](../agents/git-command-layer.md) を参照する。
- **バイナリ表示は必要な範囲を読む。** `Models.BinaryFile` はバッファを用い、履歴から抽出した一時ファイルの削除も Dispose に結び付ける。全内容の常時メモリ保持を避ける代わりに、表示中のファイル資源を管理する。
- **起動診断は通常ロガーから独立させる。** ロガー初期化前とログを書けない終了を補足する。詳細は [startup-diagnostics.md](startup-diagnostics.md)。
- **更新先を固定し、配信物の実体を検証する。** `Preferences.CanonicalUpdateBaseUrl` を正本とし、JSON からの更新 URL 上書きを受け付けない。Windows は Certum クラウド署名（Sigilune、TOTP の窓を共有しないよう 1 ジョブで全 RID）のため、`release.yml` の `windows-release` ジョブが `r2-upload` の後に `release-local.ps1` で配信し、`velopack.yml` は Windows 更新フィードを生成しない。アップロード前に最終パッケージの版・CPU・manifest と実体の整合を確認し、CI ではソース SHA、Windows では署名も確認する。`r2-upload` の清掃は Windows 成果物を全世代保護し、Windows 署名リリース側は Windows だけを清掃する。相手の manifest 更新前に新パッケージを誤削除しないための責務分離である。Windows の公開処理は R2 書込みと固定 URL 全件のパージ API の受付成功を確認してから清掃する。公開後の配信内容取得・ハッシュ照合・伝播待ちは行わず、清掃時の他チャンネル manifest 取得は保持対象の保護に使う。実行手順は [release-ci.md](../agents/release-ci.md) を参照する。
- **テーマと翻訳を資源として切り替える。** `Themes.axaml` の色・ブラシと各 locale 辞書を利用し、英語辞書を翻訳キー集合の基準とする。
- **エディタはソースを同梱し、アプリ側の拡張と分離する。** AvaloniaEdit の上流安定版を基に、日本語 IME・描画余白・矩形選択と Avalonia 12 への対応を保持する。NuGet のエディタへ置き換えず、これらの差分を維持するために直接追跡する。`TextMateHelper` は追加文法とアプリのテーマを供給し、同梱側は文書スナップショットと解析・描画資源を管理する。差分・Blame の View は読み込み時に TextMate の `Installation` を作成し、アンロード時に Dispose してイベント購読と解析資源を解放する。統合元の情報は [同梱エディタの README](../../depends/AvaloniaEdit/README.md) を参照する。
- **Velopack は参照される更新処理だけを AOT で保持する。** アセンブリ全体を `TrimmerRootAssembly` に指定すると、未使用の旧 COM API まで AOT 解析対象になるため、全体保持は行わない。更新フィードの JSON 読み取り互換性は `LibraryCompatibilityTests` で検証する。
