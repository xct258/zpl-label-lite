#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

if ! command -v mcs >/dev/null 2>&1; then
  echo "未找到 mcs。请先安装 Mono：sudo apt install mono-complete libgdiplus"
  exit 1
fi

mkdir -p dist
mcs -target:winexe -optimize+ \
  -codepage:65001 \
  -out:dist/ZplLabelLite.exe \
  -win32icon:icon.ico \
  -r:System.Windows.Forms.dll \
  -r:System.Drawing.dll \
  -r:System.Web.Extensions.dll \
  Code128.cs QrCode.cs LabelRenderer.cs Ui.cs Templates.cs TemplateDialog.cs MainForm.cs Program.cs

echo "已生成 dist/ZplLabelLite.exe"
ls -lh dist/ZplLabelLite.exe
