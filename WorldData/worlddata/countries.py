"""Flag codes and country names, as editors type them, to one ISO 3166 two-letter code."""
_TABLE = """
AR ARG Argentina|AT AUT Austria|AU AUS Australia New_South_Wales NSW Northern_Territory QLD Queensland TAS Tasmania VIC Victoria|AZ AZE Azerbaijan|BB BRB BAR Barbados|BE BEL Belgium|BG BGR BUL Bulgaria|BH BHR BRN Bahrain
BO BOL Bolivia|BR BRA Brazil|CA CAN Canada|CH CHE SUI SWI Switzerland|CL CHL CHI Chile|CN CHN China|CO COL Colombia|CR CRI CRC Costa_Rica
CY CYP Cyprus|CZ CZE Czech_Republic Czechia|DE DEU GER Germany|DK DNK DEN Denmark|DO DOM Dominican_Republic|DZ DZA ALG Algeria|EC ECU Ecuador
EE EST Estonia|EG EGY Egypt|ES ESP SPA Spain|FI FIN Finland|FR FRA France|GB GBR UK GRB United_Kingdom Great_Britain ENG England SCO Scotland WAL Wales NIR Northern_Ireland
GR GRC GRE Greece|GT GTM GUA Guatemala|HK HKG Hong_Kong|HR HRV CRO Croatia|HU HUN Hungary|ID IDN INA Indonesia|IE IRL IRE EIR Ireland Republic_of_Ireland
IL ISR Israel|IN IND India|IR IRN Iran|IS ISL Iceland|IT ITA Italy|JM JAM Jamaica|JO JOR Jordan|JP JPN JAP Japan|KE KEN Kenya|KG KGZ Kyrgyzstan
KR KOR ROK South_Korea|KW KWT KUW Kuwait|KZ KAZ Kazakhstan|LB LBN LIB Lebanon|LI LIE Liechtenstein|LK LKA SRI Sri_Lanka|LT LTU LIT Lithuania
LU LUX Luxembourg|LV LVA LAT Latvia|MA MAR Morocco|MC MCO MON Monaco|MO MAC Macau|MT MLT Malta|MU MUS Mauritius|MX MEX Mexico|MY MYS MAS Malaysia
MZ MOZ Mozambique|NG NGA Nigeria|NI NIC Nicaragua|NL NLD NED HOL Netherlands|NO NOR Norway|NZ NZL New_Zealand|OM OMN OMA Oman|PA PAN Panama|PE PER Peru
PH PHL PHI Philippines|PK PAK Pakistan|PL POL Poland|PR PRI PUR Puerto_Rico|PT PRT POR Portugal|PY PRY PAR Paraguay|QA QAT QTR Qatar|RO ROU ROM Romania
RS SRB Serbia SCG|RU RUS Russia RAF RAC AIN Russian_Automobile_Federation|SA SAU KSA Saudi_Arabia|SE SWE Sweden|SG SGP SIN Singapore|SI SVN SLO Slovenia|SK SVK SKO Slovakia
SM SMR San_Marino|SV SLV El_Salvador|TH THA Thailand|TR TUR Turkey|TW TWN TAI TPE Taiwan Chinese_Taipei|UA UKR Ukraine|US USA United_States
UY URY URU Uruguay|UZ UZB Uzbekistan|VE VEN Venezuela|VN VNM VIE Vietnam|ZA ZAF RSA South_Africa|ZW ZWE ZIM Zimbabwe|AE ARE UAE United_Arab_Emirates
AD AND Andorra|AO AGO ANG Angola|AM ARM Armenia|BY BLR Belarus|GE GEO Georgia|MD MDA Moldova|MK MKD North_Macedonia|TT TTO TRI Trinidad_and_Tobago
BM BMU Bermuda|HN HND HON Honduras|TN TUN Tunisia|SN SEN Senegal|MM MMR Myanmar|KY CYM CAY Cayman_Islands|BA BIH Bosnia_and_Herzegovina|AW ABW ARU Aruba|GY GUY Guyana|SM RSM SMR San_Marino|ZA SAF|AU South_Australia|US Minnesota Florida Connecticut Virginia CT FL|AU Australian_Capital_Territory Western_Australia|NL The_Netherlands|DE FRG
IM IMN Isle_of_Man|JE JEY Jersey|GG GGY Guernsey|XK KOS KVX Kosovo|ME MNE Montenegro|CU CUB Cuba|IQ IRQ Iraq|SY SYR Syria|BN BRU Brunei|KH CAM Cambodia|AL ALB Albania|GF GUF French_Guiana|RW RWA Rwanda|AG ATG Antigua_and_Barbuda|MG MDG MAD Madagascar
"""
CODES = {}
for _group in _TABLE.replace("\n", "|").split("|"):
    _names = _group.split()
    for _name in _names:
        CODES[_name.replace("_", " ").lower()] = _names[0]
unknown = set()


def code(flag):
    if not flag:
        return None
    found = CODES.get(flag.strip().lower())
    if found is None:
        unknown.add(flag)
    return found
