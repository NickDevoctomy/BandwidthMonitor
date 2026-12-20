# Bandwidth Monitor with System Tray Icon
# Runs speedtest every 30 minutes and displays results in context menu

# Handle --install parameter
param(
    [switch]$Install
)

if ($Install) {
    $scriptPath = $PSCommandPath
    $startupFolder = [Environment]::GetFolderPath('Startup')
    $shortcutPath = Join-Path $startupFolder "BandwidthMonitor.lnk"
    
    $WshShell = New-Object -ComObject WScript.Shell
    $Shortcut = $WshShell.CreateShortcut($shortcutPath)
    $Shortcut.TargetPath = "powershell.exe"
    $Shortcut.Arguments = "-WindowStyle Hidden -ExecutionPolicy Bypass -File `"$scriptPath`""
    $Shortcut.WorkingDirectory = Split-Path $scriptPath
    $Shortcut.WindowStyle = 7  # 7 = Hidden
    $Shortcut.Save()
    
    Write-Host "Bandwidth Monitor installed to startup: $shortcutPath"
    Write-Host "The script will run automatically on next login."
    exit
}

# Hide the PowerShell console window
Add-Type -Name Window -Namespace Console -MemberDefinition '
[DllImport("Kernel32.dll")]
public static extern IntPtr GetConsoleWindow();

[DllImport("user32.dll")]
public static extern bool ShowWindow(IntPtr hWnd, Int32 nCmdShow);
'

$consolePtr = [Console.Window]::GetConsoleWindow()
[Console.Window]::ShowWindow($consolePtr, 0) | Out-Null

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

# Configuration
$script:HomeAssistantUrl = $env:HOMEASSISTANT_URL
$script:HomeAssistantToken = $env:HOMEASSISTANT_BWMONITOR_ACCESS_TOKEN

# Global variables to store test results
$script:LastTestTime = "Never"
$script:DownloadSpeed = "N/A"
$script:UploadSpeed = "N/A"

# Create NotifyIcon
$notifyIcon = New-Object System.Windows.Forms.NotifyIcon
$notifyIcon.Icon = [System.Drawing.SystemIcons]::Information
$notifyIcon.Visible = $true
$notifyIcon.Text = "Bandwidth Monitor"

# Create Context Menu
$contextMenu = New-Object System.Windows.Forms.ContextMenuStrip

# Menu items for displaying test results
$menuLastTest = New-Object System.Windows.Forms.ToolStripMenuItem
$menuLastTest.Text = "Last Test @ Never"
$menuLastTest.Add_Click({
    $contextMenu.Close()
})

$menuDownload = New-Object System.Windows.Forms.ToolStripMenuItem
$menuDownload.Text = "Download: N/A"
$menuDownload.Add_Click({
    $contextMenu.Close()
})

$menuUpload = New-Object System.Windows.Forms.ToolStripMenuItem
$menuUpload.Text = "Upload: N/A"
$menuUpload.Add_Click({
    $contextMenu.Close()
})

$menuSeparator = New-Object System.Windows.Forms.ToolStripSeparator

# Run Test Now menu item
$menuRunNow = New-Object System.Windows.Forms.ToolStripMenuItem
$menuRunNow.Text = "Run Test Now"
$menuRunNow.Add_Click({
    Run-SpeedTest
})

# Exit menu item
$menuExit = New-Object System.Windows.Forms.ToolStripMenuItem
$menuExit.Text = "Exit"
$menuExit.Add_Click({
    $notifyIcon.Visible = $false
    $notifyIcon.Dispose()
    [System.Windows.Forms.Application]::Exit()
    Stop-Process -Id $PID
})

# Add items to context menu
$contextMenu.Items.Add($menuLastTest) | Out-Null
$contextMenu.Items.Add($menuDownload) | Out-Null
$contextMenu.Items.Add($menuUpload) | Out-Null
$contextMenu.Items.Add($menuSeparator) | Out-Null
$contextMenu.Items.Add($menuRunNow) | Out-Null
$contextMenu.Items.Add($menuExit) | Out-Null

$notifyIcon.ContextMenuStrip = $contextMenu

# Function to update Home Assistant entities
function Update-HomeAssistant {
    param(
        [double]$DownloadMbps,
        [double]$UploadMbps
    )
    
    if (-not $script:HomeAssistantUrl -or -not $script:HomeAssistantToken) {
        Write-Host "Home Assistant URL or token not configured"
        return
    }
    
    try {
        $headers = @{
            "Authorization" = "Bearer $script:HomeAssistantToken"
            "Content-Type" = "application/json"
        }
        
        # Update download speed
        $downloadBody = @{
            "value" = $DownloadMbps
        } | ConvertTo-Json
        
        Invoke-RestMethod -Uri "$script:HomeAssistantUrl/api/services/input_number/set_value" `
            -Method Post `
            -Headers $headers `
            -Body (@{
                "entity_id" = "input_number.nickpc_download_mbps"
                "value" = $DownloadMbps
            } | ConvertTo-Json) | Out-Null
        
        # Update upload speed
        Invoke-RestMethod -Uri "$script:HomeAssistantUrl/api/services/input_number/set_value" `
            -Method Post `
            -Headers $headers `
            -Body (@{
                "entity_id" = "input_number.nickpc_upload_mbps"
                "value" = $UploadMbps
            } | ConvertTo-Json) | Out-Null
        
        Write-Host "Updated Home Assistant entities"
    }
    catch {
        Write-Host "Failed to update Home Assistant: $($_.Exception.Message)"
    }
}

# Function to run speedtest
function Run-SpeedTest {
    try {
        $notifyIcon.Text = "Running speed test..."
        
        # Run speedtest-cli command
        $result = & speedtest --format=json
        
        if ($LASTEXITCODE -eq 0) {
            $speedData = $result | ConvertFrom-Json
            
            # Update global variables
            $script:LastTestTime = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
            $downloadMbps = [math]::Round($speedData.download.bandwidth * 8 / 1MB, 2)
            $uploadMbps = [math]::Round($speedData.upload.bandwidth * 8 / 1MB, 2)
            $script:DownloadSpeed = "$downloadMbps Mbps"
            $script:UploadSpeed = "$uploadMbps Mbps"
            
            # Update menu items
            $menuLastTest.Text = "Last Test @ $script:LastTestTime"
            $menuDownload.Text = "Download: $script:DownloadSpeed"
            $menuUpload.Text = "Upload: $script:UploadSpeed"
            
            $notifyIcon.Text = "Bandwidth Monitor - Last: $script:LastTestTime"
            
            # Update Home Assistant
            Update-HomeAssistant -DownloadMbps $downloadMbps -UploadMbps $uploadMbps
        }
        else {
            $notifyIcon.ShowBalloonTip(5000, "Speed Test Failed", "Error running speedtest. Make sure speedtest CLI is installed.", [System.Windows.Forms.ToolTipIcon]::Error)
        }
    }
    catch {
        $notifyIcon.ShowBalloonTip(5000, "Speed Test Error", $_.Exception.Message, [System.Windows.Forms.ToolTipIcon]::Error)
    }
}

# Timer for running tests every 30 minutes
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 1800000 # 30 minutes in milliseconds
$timer.Add_Tick({
    Run-SpeedTest
})
$timer.Start()

# Run initial test
Run-SpeedTest

# Keep the script running
$appContext = New-Object System.Windows.Forms.ApplicationContext
[System.Windows.Forms.Application]::Run($appContext)
