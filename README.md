# 大肥鱼 · FatFishPet

一只会在 Windows 桌面安家的小鲸鱼。白天出门散步，捡贝壳布置小窝，夜里换上演出服，把桌面变成小小的演唱会。

[下载 Windows 版](https://github.com/zouxinhao594-alt/FatFishPet/releases/latest/download/FatFishPet-v1.0.0-Windows-x64.zip) · [三分钟介绍视频 · 曼波原声短句与中文字幕](https://github.com/zouxinhao594-alt/FatFishPet/releases/latest/download/FatFishPet-VIBE-Mambo.mp4)

![十套衣服和每套专属的麦克风](docs/wardrobe.png)

## 开始玩

在 Windows 10 / 11 x64 上安装 .NET Framework 4.8。下载 Windows 压缩包，完整解压到可写目录，双击 `FatFishPet.exe`。偏好和小窝进度保存在同目录的 `pet.json`。

| 想做什么 | 怎么玩 |
| --- | --- |
| 打招呼 | 点击头发、脸颊或肚子。拖动可以挪位置，滚轮可以跳舞 |
| 试穿 | 右键 → 衣橱。在「试穿预览」选择「唱歌」即可静音试看十款麦克风 |
| 听歌 | 把自己的 WAV 文件放进程序旁的 `songs` 文件夹，重新打开右键菜单 → 点歌。推荐 16 位 PCM WAV，动作会随节拍和音量变化 |
| 陪伴 | 开启桌面生活，看她搭小窝、寻宝、追蝴蝶、读书打盹。还可以挑战 15 秒戳泡泡 |
| 聊天 | 配好下方模型后双击输入文字，回车发送 |
| 语音互动 | 配好本地识别后按住鼠标中键说话，松开提交。试试「换上冬日雪绒」「跳个舞」「回小窝」 |

## 可选的联网聊天

安装 Node.js 22.23 或更新版本，把模型供应商的密钥设为当前用户的环境变量 `FATFISH_API_KEY`，重新启动桌宠。请将密钥保存在本机。下列变量可以覆盖默认设置。

| 环境变量 | 用途 |
| --- | --- |
| `FATFISH_MODEL` | 默认 `deepseek-flash` |
| `FATFISH_API_BASE` | 兼容 Chat Completions 的接口前缀，默认 `https://api.deepseek.com/v1` |
| `FATFISH_NODE` | 指定 node.exe 的完整路径，默认从 PATH 查找 |
| `FATFISH_VOICE_DIR` | 自定义歌曲与本地合成文件夹，默认 `songs` |

发起聊天时会把当前消息、角色设定、心情和最近最多 12 条对话发送给你配置的模型。识别出的本地口令由桌宠处理。普通语音聊天使用转写后的文字。

已有 FatFish V2 服务的用户可以设置 `FATFISH_ROOT` 指向该项目根目录，沿用服务的角色卡和渠道配置。心情同步、控制台与语音朗读使用本机端口 3092，朗读另需将 `FATFISH_VOICE_DIR` 指向该服务的 `data/media/tts`。曼波音效用于介绍短片。

## 可选的离线语音识别

1. 使用 64 位 Python 3.11，在所用的 Python 环境安装 `numpy` 与 `sherpa-onnx`。用 `FATFISH_ASR_PYTHON` 指定该环境的 python.exe 完整路径。
2. 从 [sherpa-onnx 的 SenseVoice 模型页](https://k2-fsa.github.io/sherpa/onnx/sense-voice/pretrained.html) 下载 `sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17`。把 `model.int8.onnx` 和 `tokens.txt` 放在 `asr/listen.py` 旁边。
3. 重启桌宠。使用「语音互动」时，录音在本机内存中识别，按 Esc 可取消。

## 从源码构建

在仓库根目录用 Windows PowerShell 5.1 运行以下命令。构建脚本调用 .NET Framework 自带的 C# 编译器，把图像与服装嵌入可执行文件。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\verify.ps1 -SkipASR
```

配好语音识别及 Node.js 后，去掉 `-SkipASR` 可以用随附的问候音频验证识别和模拟聊天。用 `-Device` 可额外测试麦克风输入。

## 致谢

视频采用原创配乐、中文字幕和曼波原声短句。音效来源见 Myinstants 的[曼波](https://www.myinstants.com/en/instant/mamboman-bo-shi-ge-ju-matikanetannhauser-9173/)、[惊叹](https://www.myinstants.com/en/instant/wow-matikane-tannhauser-2945/)、[笑声](https://www.myinstants.com/en/instant/mambo-laugh-matikanetannhauser-50758/)、[招呼](https://www.myinstants.com/en/instant/mambo-matikanetannhauser-9303/)和[节奏短句](https://www.myinstants.com/en/instant/matikanetannhauser-59857/)。

离线识别使用 [SenseVoice](https://github.com/FunAudioLLM/SenseVoice) 与 [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx)。
