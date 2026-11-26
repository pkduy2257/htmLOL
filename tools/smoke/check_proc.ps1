Get-Process | Where-Object { $_.ProcessName -like "*Unity*" -or $_.ProcessName -like "*bee*" } | Format-Table Id, ProcessName, CPU, WorkingSet, Responding
