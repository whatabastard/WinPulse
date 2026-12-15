#Requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateSet('Facts','Drivers','Stability','Power','Network','Storage')][string]$View)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$facts = @{}
$rows = [Collections.Generic.List[object]]::new()
$readErrors = [Collections.Generic.List[string]]::new()
function Read-Source([string]$Name, [scriptblock]$Read) {
    try { & $Read } catch { $readErrors.Add($Name + ': ' + $_.Exception.Message) }
}
function Add-Row([string]$Title,[string]$Status,[string]$Detail,[string]$Next) {
    $rows.Add([ordered]@{title=$Title;status=$Status;detail=$Detail;next=$Next})
}
function Read-Reg([string]$Path,[string]$Name) {
    if (Test-Path -LiteralPath $Path) {
        $value = Get-ItemProperty -LiteralPath $Path -Name $Name -ErrorAction SilentlyContinue
        if ($null -ne $value -and $null -ne $value.$Name) { return [string]$value.$Name }
    }
    return 'unknown'
}
switch ($View) {
    'Facts' {
        Read-Source 'Сборка Windows' { $facts['build'] = Read-Reg 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' 'CurrentBuildNumber' }
        Read-Source 'Память' {
            $pc = Get-CimInstance Win32_ComputerSystem -OperationTimeoutSec 12
            $facts['ramGb'] = ([math]::Round($pc.TotalPhysicalMemory / 1GB,1)).ToString([Globalization.CultureInfo]::InvariantCulture)
            $facts['laptop'] = if ([int]$pc.PCSystemType -eq 2) {'1'} elseif ([int]$pc.PCSystemType -in 1,3,4,5,6,7,8) {'0'} else {'unknown'}
        }
        Read-Source 'Питание' {
            $batteries = @(Get-CimInstance Win32_Battery -OperationTimeoutSec 12)
            if ($batteries.Count -gt 0) { $facts['laptop'] = '1' }
        }
        Read-Source 'Настройки' {
            $facts['animations'] = Read-Reg 'HKCU:\Control Panel\Desktop\WindowMetrics' 'MinAnimate'
            $facts['doMode'] = Read-Reg 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config' 'DODownloadMode'
            $facts['hibernate'] = Read-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\Power' 'HibernateEnabled'
            $facts['reboot'] = if ((Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending') -or (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired')) {'1'} else {'0'}
            $facts['gameDvr'] = Read-Reg 'HKCU:\System\GameConfigStore' 'GameDVR_Enabled'
        }
        Read-Source 'Системный диск' {
            $disk = Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='$env:SystemDrive'" -OperationTimeoutSec 12
            $facts['freeGb'] = ([math]::Round($disk.FreeSpace / 1GB,1)).ToString([Globalization.CultureInfo]::InvariantCulture)
        }
        Read-Source 'Автозагрузка' { $facts['startupCount'] = [string]@(Get-CimInstance Win32_StartupCommand -OperationTimeoutSec 12).Count }
        Read-Source 'SMB1' {
            $server = Read-Reg 'HKLM:\SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters' 'SMB1'
            $client = Read-Reg 'HKLM:\SYSTEM\CurrentControlSet\Services\mrxsmb10' 'Start'
            $facts['smb1'] = if ($server -eq '0' -and $client -eq '4') {'0'} else {'unknown'}
        }
        Add-Row 'Сбор сведений завершен' 'Сведения' 'Рекомендации учитывают только успешно прочитанные признаки. Применимость каждого блока движок проверит отдельно.' 'Открой выборочные твики и прочитай причину рекомендации.'
    }
    'Drivers' {
        $drivers = @{}
        Read-Source 'Версии и сведения о подписи' {
            foreach ($d in Get-CimInstance Win32_PnPSignedDriver -OperationTimeoutSec 20) {
                if ($d.DeviceID) { $drivers[$d.DeviceID] = $d }
            }
        }
        Read-Source 'Подключенные устройства' {
            $present = @(Get-PnpDevice -PresentOnly -ErrorAction Stop)
            $facts['deviceCount'] = [string]$present.Count
            $problems = 0
            foreach ($p in $present | Sort-Object @{Expression={if ($_.Status -eq 'OK') {1} else {0}}},FriendlyName) {
                $d = $drivers[$p.InstanceId]
                $code = $null
                if ($p.PSObject.Properties['Problem'] -and $null -ne $p.Problem) { $code = [int]$p.Problem }
                $status = if ($code -eq 22) {'Отключено'} elseif ($p.Status -eq 'ERROR' -or $p.Status -eq 'DEGRADED' -or ($null -ne $code -and $code -ne 0)) {'Ошибка устройства'} elseif ($p.Status -eq 'OK') {'Работает'} else {'Нет полного статуса'}
                if ($status -eq 'Ошибка устройства') { $problems++ }
                $title = if ($p.FriendlyName) {$p.FriendlyName} else {$p.InstanceId}
                $detail = 'Класс: ' + $p.Class + '. Статус PnP: ' + $p.Status + $(if ($null -ne $code) {'. Код: ' + $code} else {'. Код ошибки недоступен'})
                if ($d) {
                    $detail += "`n" + $d.DriverProviderName + ' | версия ' + $d.DriverVersion + ' | дата пакета ' + $(if ($d.DriverDate) {$d.DriverDate.ToString('yyyy-MM-dd')} else {'нет данных'})
                    $detail += "`nСведения о подписи WMI: " + $(if ($null -eq $d.IsSigned) {'нет данных'} elseif ($d.IsSigned) {'подпись указана'} else {'подпись не указана, требуется проверка'})
                } else { $detail += "`nВерсия и сведения о подписи не получены." }
                $next = if ($status -eq 'Ошибка устройства') {'Открой диспетчер устройств, запиши код ошибки. Сравни со сбоями в разделе стабильности. Драйвер бери у производителя ПК или устройства.'} elseif ($status -eq 'Отключено') {'Устройство отключено. Это может быть твоей настройкой, не обязательно неисправность.'} else {'Переустановка не требуется только из-за возраста пакета. Если есть сбои, проверь системный журнал и повторяемый сценарий.'}
                Add-Row $title $status $detail $next
            }
            $facts['problemCount'] = [string]$problems
        }
    }
    'Stability' {
        foreach ($log in 'System','Application') {
            Read-Source ('Журнал ' + $log) {
                $events = @(Get-WinEvent -FilterHashtable @{LogName=$log;Level=1,2;StartTime=(Get-Date).AddDays(-7)} -MaxEvents 60 -ErrorAction SilentlyContinue -ErrorVariable eventReadError)
                if ($eventReadError -and @($eventReadError | Where-Object {$_.FullyQualifiedErrorId -notlike 'NoMatchingEventsFound*'}).Count) { throw $eventReadError[0] }
                foreach ($e in $events) {
                    $detail = [string]$e.Message
                    if ($detail.Length -gt 1800) { $detail = $detail.Substring(0,1800) }
                    Add-Row ($e.TimeCreated.ToString('dd.MM.yyyy HH:mm') + ' | ' + $e.ProviderName + ' | ID ' + $e.Id) 'Событие ошибки' $detail 'Запись не доказывает причину сбоя. Сопоставь время с симптомом. Kernel-Power 41 означает некорректное завершение, а не диагноз блока питания.'
                }
            }
        }
        $facts['period'] = 'Последние 7 дней, до 60 событий каждого журнала'
        if ($rows.Count -eq 0 -and $readErrors.Count -eq 0) { Add-Row 'Ошибок за последние 7 дней не найдено' 'Нет записей' 'В доступных журналах System и Application нет подходящих событий.' 'Если сбой повторяется, запиши точное время и снова проверь журнал.' }
    }
    'Power' {
        Read-Source 'Батареи' {
            $batteries = @(Get-CimInstance Win32_Battery -OperationTimeoutSec 12)
            foreach ($b in $batteries) { Add-Row $b.Name 'Батарея' ('Заряд: ' + $b.EstimatedChargeRemaining + '%. Статус батареи WMI: ' + $b.BatteryStatus) 'Проверь автономность при одинаковой яркости и нагрузке. Текущий заряд не показывает износ.' }
            if ($batteries.Count -eq 0) { Add-Row 'Батарея не обнаружена' 'Сведения' 'Система не сообщает батарею через WMI.' 'На стационарном ПК это нормально. Для ноутбука проверь драйверы и прошивку производителя.' }
        }
        if ($batteries.Count -gt 0) { Read-Source 'Емкость батареи' {
            $design = @(Get-CimInstance -Namespace root/wmi -ClassName BatteryStaticData -OperationTimeoutSec 12)
            $full = @(Get-CimInstance -Namespace root/wmi -ClassName BatteryFullChargedCapacity -OperationTimeoutSec 12)
            foreach ($d in $design) {
                $f = $full | Where-Object InstanceName -eq $d.InstanceName | Select-Object -First 1
                if ($d.DesignedCapacity -gt 0 -and $f.FullChargedCapacity -gt 0) {
                    $remaining = [math]::Round(100.0 * $f.FullChargedCapacity / $d.DesignedCapacity,1)
                    Add-Row 'Оценка сохраненной емкости' 'Данные контроллера' ($remaining.ToString() + '% от проектной. Проектная: ' + $d.DesignedCapacity + ', полная: ' + $f.FullChargedCapacity + '.') 'Оценка зависит от контроллера и калибровки. Значение выше 100% возможно и не является ошибкой программы.'
                }
            }
        }
        }
        Read-Source 'Схема питания' {
            $active = & "$env:SystemRoot\System32\powercfg.exe" /getactivescheme 2>&1
            if ($LASTEXITCODE -ne 0) { throw 'Не удалось прочитать активную схему' }
            Add-Row 'Активная схема питания' 'Текущее состояние' ($active -join "`n") 'Сравнивай температуру, шум и автономность. High Performance и Ultimate не гарантируют прирост.'
        }
    }
    'Network' {
        Read-Source 'Адаптеры' {
            foreach ($n in Get-CimInstance Win32_NetworkAdapterConfiguration -Filter 'IPEnabled=True' -OperationTimeoutSec 12) {
                Add-Row $n.Description 'Подключение' ('IP: ' + ($n.IPAddress -join ', ') + "`nШлюз: " + ($n.DefaultIPGateway -join ', ') + "`nDNS: " + ($n.DNSServerSearchOrder -join ', ')) 'Проверь, какой адаптер использует VPN. Отсутствие шлюза на виртуальном адаптере может быть нормальным.'
            }
        }
        Read-Source 'Проверка соединения' {
            $ping = New-Object Net.NetworkInformation.Ping
            try {
                $times = @(); $lost = 0
                foreach ($i in 1..4) {
                    $reply = $ping.Send('1.1.1.1',1200)
                    if ($reply.Status -eq 'Success') { $times += $reply.RoundtripTime } else { $lost++ }
                }
                $average = if ($times.Count) {[math]::Round(($times | Measure-Object -Average).Average,1).ToString() + ' мс'} else {'нет ответа'}
                Add-Row 'Доступность 1.1.1.1' '4 ICMP-запроса' ('Средняя задержка: ' + $average + '. Без ответа: ' + $lost + ' из 4.') 'ICMP могут блокировать сеть или VPN. Этот короткий тест не измеряет скорость интернета и не доказывает потерю игрового трафика.'
            } finally { $ping.Dispose() }
        }
    }
    'Storage' {
        Read-Source 'Свободное место' {
            foreach ($d in Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3' -OperationTimeoutSec 12) {
                Add-Row $d.DeviceID 'Место на диске' ('Свободно ' + [math]::Round($d.FreeSpace/1GB,1) + ' ГБ из ' + [math]::Round($d.Size/1GB,1) + ' ГБ.') 'Очистка освобождает место, но не гарантирует ускорение. Проверь выбранные категории в параметрах хранилища Windows.'
            }
        }
    }
}
[ordered]@{schemaVersion=1;view=$View;generatedAt=(Get-Date).ToString('yyyy-MM-dd HH:mm:ss');facts=$facts;rows=@($rows.ToArray());readErrors=@($readErrors.ToArray())} | ConvertTo-Json -Depth 7 -Compress
# END OF FILE | Всего твиков в файле: 0
