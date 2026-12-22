Write-Host "==================================================" -ForegroundColor Cyan
Write-Host "  可选配套：安装 TranslucentTB（让 Windows 11 任务栏变通透磨砂）" -ForegroundColor Cyan
Write-Host "==================================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "说明：AlmondQuickBox 已保留你的原生 Windows 11 任务栏。"
Write-Host "如果希望底部任务栏也像效果图一样变成柔和半透明磨砂，可一键安装开源免费的 TranslucentTB。"
Write-Host ""
$ans = Read-Host "是否现在通过 winget 安装 TranslucentTB？(Y/N)"
if ($ans -eq 'Y' -or $ans -eq 'y') {
    winget install --id 9PF4KZ2VN4W9 --source msstore --accept-package-agreements --accept-source-agreements
    Write-Host ""
    Write-Host "安装完成后打开 TranslucentTB，在托盘右键选择「Desktop -> Acrylic（亚克力）」或「Clear（全透明）」即可与油画壁纸完美融合！" -ForegroundColor Green
} else {
    Write-Host "已取消安装。"
}
Pause
