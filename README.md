# deepseek-taskbar-pet

**日本語** | [简体中文](README_cn.md)

Codex と DeepSeek Harness（dsh）の作業の様子を、タスクバーから出てくるキャラクターと吹き出しで知らせる Windows の常駐アプリ。ふだんは頭の先だけを出している。片方だけでも、両方同時でも使える。

個人が作った非公式のアプリで、DeepSeek や OpenAI とは関係がない。

| 状態 | Codex のフック | dsh のきっかけ | 表示 |
| --- | --- | --- | --- |
| 待機中 | なし | なし | 頭の先だけを出す |
| 入力中 | アプリの入力欄に未送信の文字がある（フックは使わない） | 同じ | すぐに顔を半分ほど出し、6 秒後と、その後 30 秒ごとにセリフを言う |
| 開始 | `UserPromptSubmit` | ターンの開始 | 全身を出してセリフを言う（5 秒） |
| 作業中 | 開始の表示が終わったあと | 同じ | 全身を出したまま、30 秒ごとにセリフを言う |
| 承認待ち | `PermissionRequest` | 承認か質問への回答待ち | 全身を出し、待ちが終わるまでセリフを出し続ける |
| 完了 | `Stop` | ターンの終了 | 全身を出してセリフを言い、10 秒後に待機中に戻る |
| 中断 | `Interrupt` | 中断かエラーでの終了 | 全身を出してセリフを言い、5 秒後に待機中に戻る |

複数のスレッドが動いているときは、すべて終わるまで待機中に戻らない。承認待ちのスレッドが 1 つでもあれば、承認待ちの表示を優先する。作業中や承認待ちの間に次の指示を入力しても、入力中の表示には切り替わらない。

全画面の動画やゲームを前面に表示している間、その画面では待機中・入力中・作業中の姿を隠す。開始・承認待ち・完了は表示する。

## マウス操作

- **クリック:** 待機中なら半分か全身のどちらか（ランダム）を出してセリフを言い、5 秒後に戻る。出てきているときは、見せる割合を変えずにセリフを言う
- **ドラッグ:** タスクバーに沿って左右に動かす。位置は設定ファイルに保存される
- **右クリック:** 「表示を試す」「ディスプレイ移動」「入力中の文字に反応させる」「言語 / 语言」「設定とセリフを編集」「終了」のメニューを出す（トレイアイコンの右クリックと同じ）。ディスプレイが 1 つのときは「ディスプレイ移動」を選べない

絵のない部分と吹き出しのクリックは、後ろのウインドウに通る。

## インストール

[Releases](https://github.com/swirhen/deepseek-taskbar-pet/releases/latest) から `DeepSeekTaskbarPet-Setup-<版>.exe` をダウンロードして実行し、日本語か簡体字中国語を選ぶ。64 ビット版の Windows 10（1809 以降）か Windows 11 で動く。管理者の権限も .NET も要らない。`~\.ds-taskbar-pet` に入り、選んだアプリ（Codex・dsh）に通知の設定が登録される。Windows へのサインイン時に起動するかも選べる。

署名がないため、実行するときに Windows の警告が出ることがある。

Codex は、フックの内容を確かめて承認するまで動かない。dsh は、動いていれば再起動する。

新しい版は上書きでインストールする。設定とセリフは残る。Windows の「インストールされているアプリ」からアンインストールすると、Codex と dsh の登録も外れる。設定とセリフのファイルを消すかどうかは、そのときに選ぶ。

あとから Codex や dsh を使い始めたときは、インストーラーをもう一度実行するか、`~\.ds-taskbar-pet` で次を実行する。`-Remove` を付けると登録を外す。

```powershell
powershell -ExecutionPolicy Bypass -File .\install-hooks.ps1   # Codex
powershell -ExecutionPolicy Bypass -File .\install-dsh.ps1     # dsh
```

## 設定

`~\.ds-taskbar-pet\settings.json` で、大きさ・位置・秒数・セリフを変えられる。項目の説明はファイルの中にある。保存するとすぐに反映される。

セリフは `lines` に場面ごとに書く。複数書くと、その中からランダムに選ばれる。

| 項目 | 場面 |
| --- | --- |
| `typing` | 入力中（`{title}` は使えない） |
| `start` | 開始 |
| `working` | 作業中 |
| `permission` | 承認待ち |
| `done` | 完了 |
| `interrupted` | 中断 |
| `clickHidden` | 待機中にクリックされて出てきた |
| `clickShown` | 出てきているときにクリックされた |

セリフに `{title}` と書くと、スレッドのタイトルに置き換わる（例: `"『{title}』が\n承認待ちです"`）。20 文字を超えるタイトルは省略する。タイトルがまだないときは `{title}` を含むセリフを選ばないので、含まないセリフも 1 つ以上書いておく。タイトルには依頼文の一部が入ることがある。

入力中になってから最初のセリフを言うまでの秒数は `typingDelaySeconds`、その後の間隔は `typingIntervalSeconds`、見せる割合は `typingPeek` で変えられる。`typingPeek` は、クリックで半分だけ出てくるときにも使う。右クリックの「入力中の文字に反応させる」のチェックを外す（`typingEnabled` が `false` になる）か、`typingIntervalSeconds` を 0 にすると、入力中かどうかを調べない。0 の間は、メニューのチェックを選べない。1.0.0 から更新したときは、これらの項目が `settings.json` にないので、変えたいときに書き足す（`typingEnabled` は、メニューで切り替えると書き足される）。

`port` を変えたときは、ペットを再起動して `~\.ds-taskbar-pet` にある `install-hooks.ps1` と `install-dsh.ps1` を実行し直す。

`~\.ds-taskbar-pet\pet.png` に透過 PNG を置いて再起動すると、その画像に替わる。

### 言語

右クリックの「言語 / 语言」で切り替える。いまの設定は `settings.json_ja` か `settings.json_cn` に残り、切り替え先のファイルが `settings.json` にコピーされる。書き換えたセリフは言語ごとに残り、位置・ディスプレイ・大きさ・秒数は引き継がれる。

## 開発

.NET 10 SDK と Inno Setup 6 が必要。

```powershell
.\build.ps1            # インストーラーを dist に作る
```

版は `DeepSeekTaskbarPet.csproj` の `Version` で決まる。`dsh\taskbar-pet.mjs` や登録用のスクリプトを変えたときも、インストーラーを作り直して入れ直す。

### リリース

1. `DeepSeekTaskbarPet.csproj` の `Version` を上げる
2. リリースの説明を `release-notes/v<版>.md` に書く。書かなければ、GitHub が変更の一覧から作る
3. コミットして push し、同じ版のタグを push する

```powershell
git tag v1.0.1
git push origin v1.0.1
```

GitHub Actions がインストーラーを作り、説明と SHA-256 を付けてリリースする。タグと `Version` が違うときは、リリースせずに失敗する。Actions の画面から手動で動かすと、リリースせずにインストーラーだけを作る。

### 言語を足す

言語を足すときは、`src\Texts.cs`、`settings.json_<言語>`、`installer\setup.iss`、2 つの登録用スクリプトの文に加える。`installer\ChineseSimplified.isl` は Inno Setup の配布元にある簡体字の訳。

## 仕組み

Codex のフック（`curl.exe`）と dsh のプラグイン（`dsh\taskbar-pet.mjs`）が `http://127.0.0.1:47831/hook` に通知を送り、ペットが受け取る。ペットが動いていなくても、Codex と dsh の動作には影響しない。Codex の通知に含まれるプロンプトやツールの出力は、保存も表示もしない。dsh のプラグインが送るのは、通知の種類・セッションの番号とタイトル・プロセスの番号だけ。

送り元のアプリが完了を知らせずに終了したとき、または 60 分間なにも届かないときは、待機中に戻る。

### 入力中

- どちらのアプリにも入力中を知らせる仕組みがないため、Windows の UI Automation で、Codex と DeepSeek Harness のデスクトップアプリの入力欄を 1 秒ごとに見て調べる。文字があるかを決めるために先頭の数文字だけを受け取り、保存も表示も送信もしない。
- Codex の CLI と VS Code 拡張、ブラウザで開いた dsh には対応しない。
- 画面の作りに頼っているので、アプリの更新で動かなくなることがある。そのときも、開始や完了などの通知には影響しない。

### Codex

- 承認されたかどうかを知らせるフックはないため、承認待ちになったものと同じ種類のツールの `PostToolUse` が届いた時点で作業中に戻す。時間のかかるコマンドを承認すると、終わるまで承認待ちの表示が続く。
- フックはタイトルを知らせないため、Codex が書いている `~/.codex/session_index.jsonl` から探す。公開された仕様ではないので、Codex の更新で読めなくなることがある。新しいスレッドのタイトルは開始の数秒後に付くため、最初の「開始」には間に合わない。`codex exec` のスレッドには付かない。
- フックからはプロセスが分からないため、`codex.exe` がすべて終了したときに、Codex のスレッドを終わったものとする。
- `~/.codex/hooks.json` は Codex のアプリ・CLI・VS Code 拡張で共用なので、どれで作業しても反応する。
- Codex は環境によって `cmd` か PowerShell でフックを実行する。どちらでも動くよう、コマンドは `cmd.exe /c "..."` で包んでいる。
- フックの承認は並び順でも記録されるため、`install-hooks.ps1` は既存のフックの後ろに足す。

### DeepSeek Harness

- `~/.dsh/cordis.patch.yml` は、すべてのプロファイルに適用される。別の設定フォルダを使うときは `install-dsh.ps1 -DshHome <フォルダ>` で登録する。
- 公式の `@deepseek-ai/dsh-hooks-codex` は承認待ちに対応していないので、専用のプラグインを使う。
- 承認待ちは `approval/request` と `user-questions/request` に割り込んで調べる。回答には関わらない。0.5 秒以内に決まったものは表示しない。
- 子エージェントの開始と完了は表示しない。子エージェントの承認待ちは、親のスレッドの承認待ちとして表示する。
- dsh 0.3.0-rc.4 と 0.4.0-alpha.1 の headless プロファイルで動作を確かめた。

## クレジット

- **キャラクター:** DeepSeek をもとにした二次創作の「大肥魚（Big Fat Fish）」。DeepSeek の公式のものではない
  - 原作のクジラ娘「溟月」: 上善无形（[Bilibili](https://space.bilibili.com/4456176)）。CC BY-NC-SA 4.0（[本人の宣言](https://www.bilibili.com/opus/1231977657712771073)）
  - メイド姿の二次設計: ZipZipPipe（[Bilibili](https://space.bilibili.com/4168597)）。CC BY-NC-SA 4.0（[本人の宣言](https://t.bilibili.com/1231980045693616162)）
- **元の絵:** [「哦鲸鲸……」](https://xn--pssy23gqgbz2d718b.com/works/deepseek202609150035.html)として広まっているファンアート。作者は分かっていない
- **加工:** swirhen（吹き出しと背景を外して拡大）

キャラクターと元の絵の権利は、それぞれの作者にある。元の絵の作者が分かる場合や、作者の方で掲載に問題がある場合は、[Issues](https://github.com/swirhen/deepseek-taskbar-pet/issues) で知らせてほしい。表記を直すか、画像を差し替える。

## ライセンス

- **プログラム:** [MIT License](LICENSE)
- **画像（`assets\pet.png` と `assets\pet.ico`）:** [CC BY-NC-SA 4.0](assets/LICENSE)（表示 - 非営利 - 継承 4.0 国際）。もとにした原作と二次設計の条件を引き継ぐ。MIT License の対象には含まない。アプリとインストーラーに埋め込まれた画像も同じ
- **`installer\ChineseSimplified.isl`:** Inno Setup の配布元のファイルで、その条件に従う

画像の条件は次のとおり。

- **表示:** 使うときは、上のクレジットと[ライセンス](https://creativecommons.org/licenses/by-nc-sa/4.0/deed.ja)へのリンクを示す。画像を変更したときは、そのことも書く
- **非営利:** 営利目的には使えない
- **継承:** 改変した画像を配布するときは、同じ CC BY-NC-SA 4.0 にする

表示の例:

> Image from DeepSeek Taskbar Pet, edited by swirhen from a fan art by an unknown artist, based on the whale girl "溟月" by 上善无形 and the maid design by ZipZipPipe, licensed under CC BY-NC-SA 4.0

アプリやインストーラーには画像が入っているので、そのまま再配布するときは画像の条件にも従う。商用で使うときは、画像を差し替える。
