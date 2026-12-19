param([string]$BaseUrl = 'http://127.0.0.1:5187/api/v1')

$ErrorActionPreference = 'Stop'
$created = [System.Collections.Generic.List[object]]::new()

function Invoke-Api($Method, $Path, $Body = $null) {
    $params = @{ Method = $Method; Uri = "$BaseUrl$Path" }
    if ($null -ne $Body) {
        $params.ContentType = 'application/json'
        $params.Body = ConvertTo-Json -InputObject $Body -Depth 10 -Compress
    }
    Invoke-RestMethod @params
}

function Assert-Equal($Actual, $Expected, $Message) {
    if ($Actual -ne $Expected) { throw "$Message. Otrzymano: $Actual, oczekiwano: $Expected" }
}

function Assert-Status($Method, $Path, $Body, $Status) {
    try {
        Invoke-Api $Method $Path $Body | Out-Null
        throw "Oczekiwano HTTP $Status dla $Method $Path"
    } catch {
        if (-not $_.Exception.Response -or [int]$_.Exception.Response.StatusCode -ne $Status) { throw }
    }
}

function New-Record($Resource, $Body) {
    $record = Invoke-Api Post "/$Resource" $Body
    $created.Add(@{ Resource = $Resource; Id = $record.id })
    return $record
}

# Zmienna kodu jest unikalna w izolowanej bazie testowej.
try {
    $suffix = [guid]::NewGuid().ToString('N').Substring(0, 6)
    $country = New-Record countries @{ name = "Test $suffix"; isoCode = 'QT' }
    $competition = New-Record competitions @{ name = "Liga $suffix"; countryId = $country.id; tier = 1 }
    $season = New-Record seasons @{ name = "Sezon $suffix"; startDate = '2025-01-01'; endDate = '2026-01-01' }
    $league = New-Record leagues @{ competitionId = $competition.id; seasonId = $season.id; name = "Liga $suffix" }
    $stadium = New-Record stadiums @{ name = "Stadion $suffix"; city = 'Warszawa'; capacity = $null; countryId = $country.id }
    $team = New-Record teams @{ name = "Drużyna $suffix"; city = 'Warszawa'; foundedYear = 1920; countryId = $country.id; homeStadiumId = $null }
    $guest = New-Record teams @{ name = "Goście $suffix"; city = 'Łódź'; foundedYear = 1920; countryId = $country.id; homeStadiumId = $null }
    $player = New-Record players @{ firstName = 'Jan'; lastName = 'Kowalski'; birthDate = '2000-01-01'; countryId = $country.id }
    $reserve = New-Record players @{ firstName = 'Adam'; lastName = 'Rezerwowy'; birthDate = '2001-01-01'; countryId = $country.id }
    $referee = New-Record referees @{ firstName = 'Anna'; lastName = 'Nowak'; countryId = $country.id }
    $coach = New-Record coaches @{ firstName = 'Ewa'; lastName = 'Nowak'; birthDate = '1980-01-01'; countryId = $country.id }

    Assert-Equal $country.isoCode 'QT' 'Kod kraju'
    Assert-Equal $team.homeStadiumId $null 'Opcjonalny stadion'
    Assert-Equal $stadium.capacity $null 'Opcjonalna pojemność'
    Assert-Equal (Invoke-Api Get "/teams/$($team.id)").name $team.name 'Odczyt drużyny'
    $teamUpdated = Invoke-Api Put "/teams/$($team.id)" @{ name = "Nowa $suffix"; city = 'Warszawa'; foundedYear = 1920; countryId = $country.id; homeStadiumId = $stadium.id }
    Assert-Equal $teamUpdated.homeStadiumId $stadium.id 'Edycja drużyny'
    $page = Invoke-Api Get "/competitions?countryId=$($country.id)&search=$suffix&sort=tier&page=1&pageSize=10"
    Assert-Equal $page.total 1 'Wyszukiwanie i filtrowanie'
    Assert-Status Delete "/countries/$($country.id)" $null 409
    Assert-Status Post '/teams' @{ name='Błąd'; city='Warszawa'; foundedYear=1700; countryId=$country.id; homeStadiumId=$null } 400

    $contractBody = @{ teamId=$team.id; position='forward'; startDate='2025-01-01'; endDate='2026-12-31'; shirtNumber=9; salary='1000.00'; currency='PLN' }
    $contract = Invoke-Api Post "/players/$($player.id)/contracts" $contractBody
    $reserveContract = Invoke-Api Post "/players/$($reserve.id)/contracts" @{ teamId=$team.id; position='forward'; startDate='2025-01-01'; endDate='2026-12-31'; shirtNumber=10; salary=$null; currency=$null }
    Assert-Equal $contract.salary '1000.00' 'Wynagrodzenie kontraktu'
    Assert-Status Post "/players/$($player.id)/contracts" $contractBody 409
    Assert-Equal (Invoke-Api Get "/players/$($player.id)/contracts/$($contract.id)").position 'forward' 'Odczyt kontraktu'
    Assert-Equal (Invoke-Api Get "/players?teamId=$($team.id)").total 2 'Filtrowanie zawodników według aktywnego kontraktu'
    $transfer = Invoke-Api Post "/players/$($player.id)/transfers" @{ fromTeamId=$team.id; toTeamId=$guest.id; transferDate='2026-01-01'; amount='100.00'; currency='EUR' }
    Assert-Equal (Invoke-Api Get "/players/$($player.id)/transfers/$($transfer.id)").amount '100.00' 'Kwota transferu'
    Invoke-Api Delete "/players/$($player.id)/transfers/$($transfer.id)" | Out-Null
    $injury = Invoke-Api Post "/players/$($player.id)/injuries" @{ type='strain'; startDate='2026-01-01'; endDate=$null; description='Test' }
    Assert-Equal (Invoke-Api Get "/players/$($player.id)/injuries/$($injury.id)").type 'strain' 'Typ kontuzji'
    Invoke-Api Delete "/players/$($player.id)/injuries/$($injury.id)" | Out-Null
    $job = Invoke-Api Post "/coaches/$($coach.id)/employments" @{ teamId=$team.id; startDate='2025-01-01'; endDate=$null; role='head_coach' }
    Invoke-Api Delete "/coaches/$($coach.id)/employments/$($job.id)" | Out-Null

    Invoke-Api Post "/leagues/$($league.id)/teams" @{ teamId = $team.id } | Out-Null
    Invoke-Api Post "/leagues/$($league.id)/teams" @{ teamId = $guest.id } | Out-Null
    $round = Invoke-Api Post "/leagues/$($league.id)/rounds" @{ number = 1 }
    Assert-Status Post "/leagues/$($league.id)/rounds" @{ number = 1 } 409
    $modified = Invoke-Api Put "/leagues/$($league.id)/rounds/$($round.id)" @{ number = 2 }
    Assert-Equal $modified.number 2 'Edycja kolejki'
    $match = New-Record matches @{ leagueId=$league.id; roundId=$round.id; stadiumId=$stadium.id; hostTeamId=$team.id; guestTeamId=$guest.id; refereeIds=@($referee.id); gameDate='2026-03-01T18:00:00Z'; status='scheduled' }
    Assert-Equal $match.result.hostScore 0 'Wynik meczu'
    Assert-Status Delete "/leagues/$($league.id)/rounds/$($round.id)" $null 409
    Assert-Equal (Invoke-Api Get "/matches?leagueId=$($league.id)").total 1 'Filtrowanie meczów'
    Invoke-Api Put "/matches/$($match.id)/lineup" @{ items=@(@{ teamId=$team.id; playerId=$player.id; starting=$true }, @{ teamId=$team.id; playerId=$reserve.id; starting=$false }) } | Out-Null
    Assert-Status Delete "/players/$($player.id)/contracts/$($contract.id)" $null 409
    Invoke-Api Put "/matches/$($match.id)/period-ends" @{ items=@(@{period=1; time=@{minute=45;added=2}}) } | Out-Null
    $goal = Invoke-Api Post "/matches/$($match.id)/events" @{ type='goal'; teamId=$team.id; playerId=$player.id; assistPlayerId=$null; period=1; time=@{minute=45;added=1}; sequence=1; description='' }
    Assert-Equal (Invoke-Api Get "/matches/$($match.id)").result.hostScore 1 'Wynik po bramce'
    Invoke-Api Put "/matches/$($match.id)" @{ leagueId=$league.id; roundId=$round.id; stadiumId=$stadium.id; hostTeamId=$team.id; guestTeamId=$guest.id; refereeIds=@($referee.id); gameDate='2026-03-01T18:00:00Z'; status='finished' } | Out-Null
    $statistics = Invoke-Api Get "/players/$($player.id)/statistics?leagueId=$($league.id)&teamId=$($team.id)"
    Assert-Equal $statistics.goals 1 'Statystyka bramek'
    Assert-Equal $statistics.minutes 92 'Minuty wraz z doliczonym czasem pierwszej połowy'
    Assert-Equal (Invoke-Api Get "/leagues/$($league.id)/top-scorers").items[0].playerId $player.id 'Klasyfikacja strzelców'
    Assert-Equal (Invoke-Api Get "/leagues/$($league.id)/standings").items[0].points 3 'Punkty w tabeli'
    Assert-Status Post "/matches/$($match.id)/events" @{ type='goal'; teamId=$team.id; playerId=$player.id; assistPlayerId=$null; period=1; time=@{minute=45;added=3}; sequence=2; description='' } 409
    $sub = Invoke-Api Post "/matches/$($match.id)/substitutions" @{ teamId=$team.id; playerOutId=$player.id; playerInId=$reserve.id; period=2; time=@{minute=46;added=0}; sequence=2 }
    Assert-Equal (Invoke-Api Get "/players/$($player.id)/statistics?leagueId=$($league.id)").minutes 48 'Minuty zawodnika schodzącego po 45+2 i 46 minucie'
    Assert-Equal (Invoke-Api Get "/players/$($reserve.id)/statistics?leagueId=$($league.id)").minutes 44 'Minuty zawodnika wchodzącego'
    Invoke-Api Delete "/matches/$($match.id)/substitutions/$($sub.id)" | Out-Null
    Invoke-Api Delete "/matches/$($match.id)/events/$($goal.id)" | Out-Null
    Invoke-Api Put "/matches/$($match.id)/lineup" @{ items=@() } | Out-Null
    Invoke-Api Put "/matches/$($match.id)/period-ends" @{ items=@() } | Out-Null
    Invoke-Api Delete "/matches/$($match.id)" | Out-Null
    $created.RemoveAt($created.Count - 1)
    $standings = Invoke-Api Get "/leagues/$($league.id)/standings"
    Assert-Equal $standings.items.Count 2 'Tabela zawiera drużyny bez meczów'
    Invoke-Api Delete "/leagues/$($league.id)/rounds/$($round.id)" | Out-Null
    Invoke-Api Delete "/leagues/$($league.id)/teams/$($team.id)" | Out-Null
    Invoke-Api Delete "/leagues/$($league.id)/teams/$($guest.id)" | Out-Null
    Invoke-Api Delete "/players/$($player.id)/contracts/$($contract.id)" | Out-Null
    Invoke-Api Delete "/players/$($reserve.id)/contracts/$($reserveContract.id)" | Out-Null
    Write-Output 'Testy podstawowych zasobów i ligi zakończone powodzeniem.'
}
finally {
    $cleanup = @($created)
    [array]::Reverse($cleanup)
    foreach ($item in $cleanup) {
        try { Invoke-Api Delete "/$($item.Resource)/$($item.Id)" | Out-Null }
        catch { Write-Warning "Nie udało się usunąć rekordu testowego $($item.Resource)/$($item.Id)." }
    }
}
