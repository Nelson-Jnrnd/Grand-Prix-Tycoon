# Audit of the database

## What is there

| Item | There | Expected | Share |
| --- | --- | --- | --- |
| season page | 805 | 873 | 92.2 % |
| final standings | 797 | 803 | 99.3 % |
| entry list | 790 | 805 | 98.1 % |
| races with a winner | 13,264 | 13,303 | 99.7 % |
| places filled in each race | 228,635 | 229,606 | 99.6 % |
| race dates | 13,036 | 13,324 | 97.8 % |
| circuits | 13,036 | 13,324 | 97.8 % |
| results with a team | 252,414 | 254,608 | 99.1 % |
| countries of drivers | 23,594 | 23,742 | 99.4 % |
| birth dates of drivers | 14,784 | 23,742 | 62.3 % |

765 of 873 seasons have all they need: season page, final standings, entry list, races with a winner, places filled in each race.

## Seasons that lack something needed

- Formula Abarth and Azzurra, season page: 2005, 2006, 2007, 2008, 2009
- Atlantic Championship, entry list: 2000, 2001, 2002
- Atlantic Championship, races with a winner: 2000, 2001, 2002
- Auto GP and Euroseries 3000, places filled in each race: 2016
- Auto GP and Euroseries 3000, races with a winner: 2016
- F3 Cup of Central Europe, places filled in each race: 2016, 2017
- F3 Cup of Central Europe, races with a winner: 2013, 2016, 2017
- F3 Cup of Central Europe, final standings: 2013
- Australian Formula 3 and Drivers' Championship, entry list: 2004, 2005, 2006
- Australian Formula 3 and Drivers' Championship, races with a winner: 2001, 2002, 2003, 2004, 2005, 2006, 2008, 2014, 2015, 2016
- French Formula Three, season page: 2000
- Italian Formula Three, places filled in each race: 2006
- Italian Formula Three, season page: 2000, 2001
- Formula 3 Sudamericana, races with a winner: 2011
- Formula 3 Sudamericana, season page: 2000, 2001, 2002, 2003, 2004, 2005, 2006, 2007
- Formula Trophy UAE, season page: 2026
- Formula 4 South America and Argentina, season page: 2017, 2020
- Australian F4, places filled in each race: 2025, 2026
- F4 Danish and Nordic, places filled in each race: 2025
- F4 Danish and Nordic, season page: 2026
- NACAM Formula 4, races with a winner: 2021
- NACAM Formula 4, final standings: 2021
- SMP F4 Championship, places filled in each race: 2025
- SMP F4 Championship, season page: 2020, 2021, 2022, 2023, 2024
- Formula 4 South East Asia, entry list: 2026
- Formula 4 South East Asia, season page: 2024
- Formula BMW Asia and Formula Masters, season page: 2006, 2007, 2008
- Formula BMW ADAC and Talent Cup, entry list: 2012
- Formula BMW ADAC and Talent Cup, races with a winner: 2011
- Formula BMW ADAC and Talent Cup, final standings: 2011
- Formula Renault 2.0 Germany, season page: 2000, 2001, 2002, 2003, 2006
- Formula Renault 2.0 France and West Europe, season page: 2000, 2001, 2002, 2003
- Formula Renault 2.0 UK, season page: 2012
- Formula Renault 2000 Eurocup, entry list: 2000
- Formula Renault 2000 Eurocup, races with a winner: 2000
- Asian Formula Renault, races with a winner: 2013, 2014, 2018
- Asian Formula Renault, season page: 2000, 2001, 2002, 2003, 2004, 2005, 2006, 2007, 2008, 2009, 2010, 2011, 2012
- Asian Formula Renault, final standings: 2013, 2014
- Formula Renault BARC, season page: 2006, 2007, 2008, 2009
- MRF Challenge, places filled in each race: 2014
- MRF Challenge, races with a winner: 2014
- MRF Challenge, season page: 2021, 2022
- USF2000, entry list: 2003, 2004, 2005, 2006
- USF2000, places filled in each race: 2006, 2012
- USF2000, season page: 2000, 2001, 2002
- USF Pro 2000 (Star Mazda, Pro Mazda), entry list: 2007, 2008
- USF Pro 2000 (Star Mazda, Pro Mazda), season page: 2000, 2001, 2002, 2003, 2004, 2005, 2006
- V de V Challenge Monoplace, races with a winner: 2018
- V de V Challenge Monoplace, final standings: 2018

## What looks wrong

| Check | Severity | Times | Seasons |
| --- | --- | --- | --- |
| winners | error | 27 | 14 |
| no_entries | error | 14 | 14 |
| no_standings | error | 6 | 6 |
| age | error | 1 | 1 |
| shared_position | warning | 315 | 168 |
| missing_places | warning | 71 | 19 |
| winner_differs | warning | 58 | 20 |
| race_count_differs | warning | 16 | 16 |
| no_race_results | warning | 15 | 15 |
| points_out_of_order | warning | 7 | 7 |
| rounds_not_read | warning | 7 | 7 |
| date_order | warning | 5 | 5 |
| no_dates | warning | 1 | 1 |

## Compared with the career tables of driver pages

| Value | Same | Compared | Share |
| --- | --- | --- | --- |
| races | 9,888 | 10,522 | 94.0 % |
| wins | 10,359 | 10,447 | 99.2 % |
| podiums | 9,827 | 10,063 | 97.7 % |
| poles | 10,172 | 10,496 | 96.9 % |
| fastest_laps | 9,571 | 10,099 | 94.8 % |
| points | 9,912 | 10,209 | 97.1 % |
| position | 9,590 | 9,767 | 98.2 % |
