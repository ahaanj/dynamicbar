# Run in an interactive Windows 11 session with Dynamic Bar closed.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Exe)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$Exe = (Resolve-Path -LiteralPath $Exe).Path
if (Get-Process -Name DynamicBar -ErrorAction SilentlyContinue) {
    throw 'Exit the running Dynamic Bar through its tray menu before this check.'
}
function Find-Element($root, $property, $value) {
    $condition = [System.Windows.Automation.PropertyCondition]::new($property, $value)
    $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}
function Wait-For($action, [string]$description) {
    $until = [DateTime]::UtcNow.AddSeconds(12)
    do {
        $result = & $action
        if ($result) { return $result }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $until)
    throw "Timed out waiting for $description."
}
function Click-Named([string]$name) {
    $element = Wait-For { Find-Element $window ([System.Windows.Automation.AutomationElement]::NameProperty) $name } $name
    $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function By-Id([string]$id) {
    Find-Element $window ([System.Windows.Automation.AutomationElement]::AutomationIdProperty) $id
}

$process = Start-Process -FilePath $Exe -PassThru
try {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $window = Wait-For {
        if ($process.HasExited) { throw "Dynamic Bar exited with code $($process.ExitCode)." }
        $condition = [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $process.Id)
        $title = [System.Windows.Automation.PropertyCondition]::new(
            [System.Windows.Automation.AutomationElement]::NameProperty, 'Dynamic Bar')
        $both = [System.Windows.Automation.AndCondition]::new($condition, $title)
        $root.FindFirst([System.Windows.Automation.TreeScope]::Children, $both)
    } 'the native overlay window'
    Click-Named 'Open Dynamic Bar'
    Click-Named 'Calculator'
    $inputBox = Wait-For { By-Id 'Input' } 'calculator input'
    $inputBox.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('(2+3)*4')
    Click-Named '='
    $null = Wait-For { $r=By-Id 'Result'; $r -and $r.Current.Name -eq '20' } 'calculator result 20'
    Click-Named 'Music'
    $null = Wait-For { By-Id 'Track' } 'music view'
    Click-Named 'Weather'
    $null = Wait-For { By-Id 'Query' } 'weather city search'
    Click-Named 'Teleprompter'
    $null = Wait-For { By-Id 'Editor' } 'script editor'
    Click-Named 'Timer and stopwatch'
    $null = Wait-For { By-Id 'WatchDigits' } 'stopwatch'
    Click-Named 'Collapse Dynamic Bar'
    $null = Wait-For { By-Id 'Compact' } 'compact pill'
    Write-Output 'PASS: Standalone launch, five tool views, calculator result and collapse.'
}
finally {
    if (-not $process.HasExited) {
        if ($window) {
            try { $window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() }
            catch { Write-Warning 'Use Exit in the Dynamic Bar tray menu to finish cleanup.' }
        }
        $process.Dispose()
    }
}
