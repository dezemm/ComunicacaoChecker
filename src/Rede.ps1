$p = if ($env:CC_PAYLOAD) { ConvertFrom-Json -InputObject $env:CC_PAYLOAD }

function Adapter([guid] $id) {
    $found = @(Get-NetAdapter -IncludeHidden | Where-Object { $_.InterfaceGuid -and [guid]$_.InterfaceGuid -eq $id })
    if ($found.Count -ne 1) { throw "Adaptador $id não localizado de forma inequívoca." }
    $found[0]
}

function Read-NetState([scriptblock] $read) {
    try { & $read }
    catch {
        if ($_.CategoryInfo.Category -ne 'ObjectNotFound' -or $_.FullyQualifiedErrorId -notlike 'CmdletizationQuery_NotFound*') { throw }
    }
}

function Snapshot($adapter) {
    $id = [guid]$adapter.InterfaceGuid
    $index = $adapter.ifIndex
    $families = foreach ($family in @('IPv4','IPv6')) {
        $nic = Read-NetState { Get-NetIPInterface -InterfaceIndex $index -AddressFamily $family -PolicyStore ActiveStore }
        if (!$nic) { continue }
        if (@($nic).Count -ne 1) { throw "Mais de uma interface $family para o adaptador $id." }
        $service = if ($family -eq 'IPv4') { 'Tcpip' } else { 'Tcpip6' }
        $path = 'SYSTEM\CurrentControlSet\Services\{0}\Parameters\Interfaces\{1}' -f $service, $id.ToString('B')
        $key = [Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($path)
        $static = if ($key) {
            try { $key.GetValue('NameServer') } finally { $key.Dispose() }
        }
        $dns = @(Get-DnsClientServerAddress -InterfaceIndex $index -AddressFamily $family | ForEach-Object ServerAddresses | Where-Object { $_ })
        $prefix = if ($family -eq 'IPv4') { '0.0.0.0/0' } else { '::/0' }
        $addresses = @{ InterfaceIndex=$index; AddressFamily=$family }
        $routes = @{ InterfaceIndex=$index; AddressFamily=$family; DestinationPrefix=$prefix }
        $active = @(Read-NetState { Get-NetIPAddress @addresses -PolicyStore ActiveStore } |
            ForEach-Object { [ordered]@{ address=$_.IPAddress; prefix=[int]$_.PrefixLength; skipAsSource=[bool]$_.SkipAsSource } })
        $manual = @(Read-NetState { Get-NetIPAddress @addresses -PolicyStore PersistentStore } | Where-Object PrefixOrigin -eq 'Manual' |
            ForEach-Object { [ordered]@{ address=$_.IPAddress; prefix=[int]$_.PrefixLength; skipAsSource=[bool]$_.SkipAsSource } })
        $activeGateways = @(Read-NetState { Get-NetRoute @routes -PolicyStore ActiveStore } |
            ForEach-Object { [ordered]@{ address=$_.NextHop; metric=[int]$_.RouteMetric } })
        $gateways = @(Read-NetState { Get-NetRoute @routes -PolicyStore PersistentStore } |
            ForEach-Object { [ordered]@{ address=$_.NextHop; metric=[int]$_.RouteMetric } })
        $staticServers = @()
        if ($static) {
            $staticServers = @(([string]::Join(' ', @($static))) -split '[,\s]+' | Where-Object { $_ } |
                ForEach-Object { [Net.IPAddress]::Parse($_).ToString() })
        }
        [ordered]@{
            family=$family; dhcp=([string]$nic.Dhcp -eq 'Enabled')
            routerDiscovery=[string]$nic.RouterDiscovery; dnsManual=($staticServers.Count -gt 0)
            dns=$dns; staticDns=$staticServers; active=$active; manual=$manual
            activeGateways=$activeGateways; gateways=$gateways
        }
    }
    [ordered]@{ id=$id; name=$adapter.Name; status=[string]$adapter.Status; families=@($families) }
}

function Set-Dns($index, [string] $family, [string[]] $servers) {
    $netsh = Join-Path ([Environment]::SystemDirectory) 'netsh.exe'
    $family = $family.ToLowerInvariant()
    if ($family -notin @('ipv4','ipv6')) { throw 'Família IP inválida.' }
    foreach ($server in $servers) {
        $parsed = [Net.IPAddress]::Parse($server)
        if (($family -eq 'ipv4') -ne ($parsed.AddressFamily -eq 'InterNetwork')) { throw 'Família DNS incompatível.' }
    }
    if ($servers.Count -eq 0) {
        $out = & $netsh interface $family set dnsservers "name=$index" source=dhcp
        if ($LASTEXITCODE -ne 0) { throw ($out -join ' ') }
        $out
        return
    }
    $out = & $netsh interface $family set dnsservers "name=$index" source=static "address=$($servers[0])" validate=no
    if ($LASTEXITCODE -ne 0) { throw ($out -join ' ') }
    $out
    for ($i=1; $i -lt $servers.Count; $i++) {
        $out = & $netsh interface $family add dnsservers "name=$index" "address=$($servers[$i])" "index=$($i+1)" validate=no
        if ($LASTEXITCODE -ne 0) { throw ($out -join ' ') }
        $out
    }
}

function Same($left, $right) {
    (ConvertTo-Json -InputObject @($left) -Compress -Depth 6) -ceq (ConvertTo-Json -InputObject @($right) -Compress -Depth 6)
}

function Restore-IP($index, $family, $old, $now) {
    $prefix = if ($family -eq 'IPv4') { '0.0.0.0/0' } else { '::/0' }
    $oldAddresses = @($old.manual | ForEach-Object { "$($_.address)/$($_.prefix)/$($_.skipAsSource)" })
    $oldRoutes = @($old.gateways | ForEach-Object { "$($_.address)/$($_.metric)" })
    foreach ($route in $now.gateways) {
        if ("$($route.address)/$($route.metric)" -notin $oldRoutes) {
            Remove-NetRoute -InterfaceIndex $index -PolicyStore PersistentStore -DestinationPrefix $prefix -NextHop $route.address -Confirm:$false
        }
    }
    foreach ($address in $now.manual) {
        if ("$($address.address)/$($address.prefix)/$($address.skipAsSource)" -notin $oldAddresses) {
            Remove-NetIPAddress -InterfaceIndex $index -PolicyStore PersistentStore -IPAddress $address.address -Confirm:$false
        }
    }
    $newAddresses = @($now.manual | ForEach-Object { "$($_.address)/$($_.prefix)/$($_.skipAsSource)" })
    foreach ($address in $old.manual) {
        if ("$($address.address)/$($address.prefix)/$($address.skipAsSource)" -notin $newAddresses) {
            New-NetIPAddress -InterfaceIndex $index -IPAddress $address.address -PrefixLength $address.prefix -AddressFamily $family -SkipAsSource $address.skipAsSource | Out-Null
        }
    }
    $newRoutes = @($now.gateways | ForEach-Object { "$($_.address)/$($_.metric)" })
    foreach ($route in $old.gateways) {
        if ("$($route.address)/$($route.metric)" -notin $newRoutes) {
            New-NetRoute -InterfaceIndex $index -DestinationPrefix $prefix -NextHop $route.address -RouteMetric $route.metric | Out-Null
        }
    }
    $current = Get-NetIPInterface -InterfaceIndex $index -AddressFamily $family -PolicyStore ActiveStore
    if (([string]$current.Dhcp -eq 'Enabled') -ne $old.dhcp) {
        $dhcp = if ($old.dhcp) { 'Enabled' } else { 'Disabled' }
        Set-NetIPInterface -InterfaceIndex $index -AddressFamily $family -Dhcp $dhcp
    }
    if ($family -eq 'IPv6' -and [string]$current.RouterDiscovery -ne $old.routerDiscovery) {
        Set-NetIPInterface -InterfaceIndex $index -AddressFamily $family -RouterDiscovery $old.routerDiscovery
    }
}

switch ($env:CC_OPERATION) {
    'boot' {
        (Get-CimInstance -ClassName Win32_OperatingSystem).LastBootUpTime.ToUniversalTime().ToString('o')
    }
    'snapshot' {
        $adapters = if ($p.id) { @(Snapshot (Adapter $p.id)) } else {
            @(Get-NetAdapter -IncludeHidden | Where-Object { $_.InterfaceGuid -and $_.ifIndex -gt 0 } | ForEach-Object { Snapshot $_ })
        }
        ConvertTo-Json -InputObject @($adapters) -Depth 9 -Compress
    }
    'public-dns' {
        $adapter = Adapter $p.id
        $servers = @('8.8.8.8','1.1.1.1')
        Set-Dns $adapter.ifIndex 'IPv4' $servers
        $after = (Snapshot $adapter).families | Where-Object family -eq 'IPv4'
        if (!$after.dnsManual -or !(Same $after.staticDns $servers)) { throw 'A verificação do DNS público falhou.' }
        "DNS IPv4 verificado: $($after.staticDns -join ', ')"
    }
    'restore' {
        $adapter = Adapter $p.adapter.id
        $index = $adapter.ifIndex
        $current = Snapshot $adapter
        $errorsFound = @()
        foreach ($old in $p.adapter.families) {
            $family = $old.family
            try {
                if ($family -cnotin @('IPv4','IPv6')) { throw 'Família IP inválida.' }
                $now = $current.families | Where-Object family -eq $family
                if (!$now) { throw 'Família IP não localizada no adaptador.' }
                if ($p.restoreIp) { Restore-IP $index $family $old $now }
                if ($old.dnsManual -ne $now.dnsManual -or !(Same $old.staticDns $now.staticDns)) {
                    Set-Dns $index $family @($old.staticDns)
                }
                $after = (Snapshot $adapter).families | Where-Object family -eq $family
                if (!$after -or $after.dnsManual -ne $old.dnsManual -or !(Same $after.staticDns $old.staticDns)) {
                    throw 'O modo ou a ordem do DNS diverge do ponto salvo.'
                }
                if ($p.restoreIp) {
                    $expectedAddresses = @($old.manual | ForEach-Object { "$($_.address)/$($_.prefix)/$($_.skipAsSource)" } | Sort-Object)
                    $actualAddresses = @($after.manual | ForEach-Object { "$($_.address)/$($_.prefix)/$($_.skipAsSource)" } | Sort-Object)
                    $expectedRoutes = @($old.gateways | ForEach-Object { "$($_.address)/$($_.metric)" } | Sort-Object)
                    $actualRoutes = @($after.gateways | ForEach-Object { "$($_.address)/$($_.metric)" } | Sort-Object)
                    if ($after.dhcp -ne $old.dhcp -or ($family -eq 'IPv6' -and $after.routerDiscovery -ne $old.routerDiscovery) -or
                        !(Same $actualAddresses $expectedAddresses) -or !(Same $actualRoutes $expectedRoutes)) {
                        throw 'DHCP, IP fixo, descoberta de roteador ou gateway diverge do ponto salvo.'
                    }
                }
                "$family verificado."
            } catch { $errorsFound += "$($family): $($_.Exception.Message)" }
        }
        if ($errorsFound.Count) { throw ($errorsFound -join ' | ') }
    }
    'firewall' {
        $active = @(Get-NetConnectionProfile | ForEach-Object {
            if ($_.NetworkCategory -eq 'DomainAuthenticated') { 'Domain' } else { [string]$_.NetworkCategory }
        } | Select-Object -Unique)
        $profiles = if ($active.Count) { @(Get-NetFirewallProfile -PolicyStore ActiveStore | Where-Object Name -in $active) } else { @() }
        if (!$profiles) { 'Nenhum perfil ativo foi identificado.' }
        foreach ($profile in $profiles) {
            "$($profile.Name): ativo na rede, firewall=$($profile.Enabled), registro de bloqueio=$($profile.LogBlocked)"
            $path = [Environment]::ExpandEnvironmentVariables($profile.LogFileName)
            if (Test-Path -LiteralPath $path -PathType Leaf) {
                try {
                    $drops = @(Get-Content -LiteralPath $path -Tail 400 |
                        Where-Object { $_ -match '^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} DROP ' } |
                        Select-Object -Last 15)
                    if (!$drops.Count) { 'Nenhum bloqueio nas últimas 400 linhas.' }
                    foreach ($line in $drops) {
                        if ($line -match '^(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} DROP (?:TCP|UDP|ICMP|ICMPV6|[0-9]+) [0-9a-fA-F:.%-]+ [0-9a-fA-F:.%-]+ [0-9-]+ [0-9-]+)') {
                            $matches[1]
                        }
                    }
                } catch { 'Arquivo de bloqueio sem acesso de leitura.' }
            } else { 'Arquivo de bloqueio indisponível.' }
        }
        try {
            Get-WinEvent -FilterHashtable @{LogName='Security'; Id=5152,5157; StartTime=(Get-Date).AddDays(-1)} -MaxEvents 10 |
                ForEach-Object { "Evento de bloqueio $($_.Id) em $($_.TimeCreated.ToString('yyyy-MM-dd HH:mm:ss'))" }
        } catch { 'Eventos de bloqueio da auditoria indisponíveis ou ausentes nas últimas 24 horas.' }
    }
    default { throw 'Operação de rede inválida.' }
}
