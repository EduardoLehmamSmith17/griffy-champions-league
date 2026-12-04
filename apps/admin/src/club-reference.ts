/**
 * Reference list of clubs by country and league, with the names used inside EA SPORTS FC 27 (unlicensed clubs keep
 * their in-game names, e.g. "Lombardia FC"). Only fills the "Novo clube" form: nothing here is saved until the
 * organizer clicks save, and everything stays editable. Stars are not included (no complete official source); the
 * organizer sets them per game version.
 *
 * Source: fifauteam.com "FC 27 Best Teams" (league headers and club names), collected on 04/12/2026. Only leagues read
 * in full are listed. To update for a new season, replace the club lists below.
 */
export interface ReferenceLeague {
  country: string;
  league: string;
  clubs: readonly string[];
}

const list = (clubs: string) => clubs.split(';').map((c) => c.trim());

export const clubReferenceSource = 'Catálogo FC 27 (fifauteam.com, 04/12/2026)';

export const clubReference: readonly ReferenceLeague[] = [
  {
    country: 'Inglaterra',
    league: 'Premier League',
    clubs: list(
      'Manchester City; Liverpool; Arsenal; Manchester United; Newcastle United; Tottenham; Chelsea; Nottingham Forest; Brentford; Aston Villa; Crystal Palace; Bournemouth; Sunderland; Brighton & Hove Albion; West Ham; Everton; Leeds United; Fulham; Burnley; Wolverhampton',
    ),
  },
  {
    country: 'Inglaterra',
    league: 'EFL Championship',
    clubs: list(
      'Southampton; Coventry City; Hull City; Ipswich Town; Middlesbrough; Norwich City; West Bromwich Albion; Bristol City; Derby County; Sheffield United; Wrexham; Birmingham City; Millwall; Leicester City; Watford; Preston North End; Swansea City; Stoke City; Charlton Athletic; Queens Park Rangers; Portsmouth; Blackburn Rovers; Oxford United; Sheffield Wednesday',
    ),
  },
  {
    country: 'Espanha',
    league: 'LALIGA EA SPORTS',
    clubs: list(
      'FC Barcelona; Real Madrid; Atlético de Madrid; Athletic Club; RC Deportivo; Real Betis; Villarreal CF; Real Sociedad; Celta; Rayo Vallecano; RCD Espanyol; D. Alavés; CA Osasuna; Sevilla FC; Getafe CF; Valencia CF; Levante UD; R. Racing Club; Elche CF; Málaga CF',
    ),
  },
  {
    country: 'Espanha',
    league: 'LALIGA HYPERMOTION',
    clubs: list(
      'Girona FC; UD Almería; RCD Mallorca; UD Las Palmas; CD Leganés; R. Oviedo; CD Castellón; SD Eibar; R. Sporting; Burgos CF; R. Valladolid CF; Albacete BP; CE Sabadell; Córdoba CF; Granada CF; CD Eldense; CD Tenerife; Cádiz CF; Celta Fortuna; AD Ceuta FC; Real Sociedad B; FC Andorra',
    ),
  },
  {
    country: 'Alemanha',
    league: 'Bundesliga',
    clubs: list(
      'Bayern Munich; Borussia Dortmund; Bayer Leverkusen; VfB Stuttgart; Mainz 05; RB Leipzig; TSG Hoffenheim; SC Freiburg; Eintracht Frankfurt; FC Augsburg; Werder Bremen; Borussia Mönchengladbach; Schalke 04; 1. FC Köln; Union Berlin; SV Elversberg; Hamburger SV; SC Paderborn 07',
    ),
  },
  {
    country: 'Alemanha',
    league: '2. Bundesliga',
    clubs: list(
      '1. FC Heidenheim; 1. FC Kaiserslautern; VfL Bochum 1848; VfL Wolfsburg; FC St. Pauli; Hannover 96; Hertha BSC; VfL Osnabrück; 1. FC Nürnberg; Arminia Bielefeld; Holstein Kiel; 1. FC Magdeburg; SV Darmstadt 98; Dynamo Dresden; Karlsruher SC; Greuther Fürth; Eintracht Braunschweig; Energie Cottbus',
    ),
  },
  {
    country: 'Itália',
    league: 'Serie A',
    clubs: list(
      'Lombardia FC; SSC Napoli; AS Roma; Como 1907; Milano FC; Juventus FC; Bergamo Calcio; SS Lazio; Bologna FC; Torino FC; Sassuolo; ACF Fiorentina; Cagliari Calcio; Frosinone Calcio; Genoa CFC; Parma Calcio; Venezia FC; AC Monza; US Lecce',
    ),
  },
  {
    country: 'Itália',
    league: 'Serie B',
    clubs: list(
      'Palermo; Cremonese; Sampdoria; Hellas Verona; Modena; Pisa; Padova; Empoli; Avellino; Südtirol; Ascoli; Cesena; Catanzaro; Benevento; Virtus Entella; Mantova; SS Arezzo; SS Juve Stabia; Carrarese',
    ),
  },
  {
    country: 'França',
    league: 'Ligue 1',
    clubs: list(
      'Paris Saint-Germain; Stade Rennais FC; LOSC; OL; Paris FC; AS Monaco; RC Lens; OM; Stade Brestois 29; OGC Nice; Strasbourg; FC Lorient; Angers SCO; Toulouse FC; AJ Auxerre; Havre AC; ESTAC Troyes; Le Mans FC',
    ),
  },
  {
    country: 'França',
    league: 'Ligue 2',
    clubs: list(
      'AS Saint-Étienne; FC Nantes; FC Metz; Stade de Reims; USL Dunkerque; Montpellier; Pau FC; Grenoble Foot 38; Red Star FC; En Avant Guingamp; FC Annecy; Rodez AF; AS Nancy Lorraine; Clermont Foot 63; US Boulogne CO; FCSM; Dijon; Laval MFC',
    ),
  },
  {
    country: 'Portugal',
    league: 'Primeira Liga',
    clubs: list(
      'SL Benfica; FC Porto; Sporting CP; SC Braga; FC Famalicão; Estoril Praia; Vitória SC; Arouca; Santa Clara; Gil Vicente; Casa Pia AC; Estrela Amadora; Nacional; Rio Ave FC; Académico; Marítimo M.; Moreirense FC; FC Alverca',
    ),
  },
  {
    country: 'Holanda',
    league: 'Eredivisie',
    clubs: list(
      'PSV; Ajax; Feyenoord; AZ; N.E.C. Nijmegen; FC Twente; FC Utrecht; Fortuna Sittard; sc Heerenveen; Go Ahead Eagles; Sparta Rotterdam; PEC Zwolle; FC Groningen; Excelsior; ADO Den Haag; Willem II; SC Cambuur; Telstar',
    ),
  },
  {
    country: 'Bélgica',
    league: 'Pro League',
    clubs: list(
      'KRC Genk; Club Brugge; RSC Anderlecht; Sint-Truiden; Standard Liège; SK Beveren; R. Union Saint-Gilloise; KVC Westerlo; KAA Gent; Zulte Waregem; KV Kortrijk; KV Mechelen; Sporting Charleroi; OH Leuven; Royal Antwerp FC; Lommel SK; RAAL La Louvière; Cercle Brugge',
    ),
  },
  {
    country: 'Turquia',
    league: 'Süper Lig',
    clubs: list(
      'Galatasaray; Fenerbahçe; Trabzonspor; Beşiktaş; Başakşehir; Çorum FK; Samsunspor; Konyaspor; Kasımpaşa; Amed; Göztepe; Kocaelispor; Erzurum FK; Gaziantep; Alanyaspor; Çaykur Rizespor; Gençlerbirliği; Eyüpspor',
    ),
  },
  {
    country: 'Arábia Saudita',
    league: 'MBS Pro League',
    clubs: list(
      'Al Nassr; Al Hilal; Al Ahli; Al Qadsiah; Al Ittihad; Al Shabab; Diriyah; Neom SC; Al Taawoun; Al Ettifaq; Abha; Al Hazem; Al Faisaly; Al Fayha; Al Fateh; Al Kholood; Al Riyadh',
    ),
  },
  {
    country: 'Estados Unidos',
    league: 'Major League Soccer',
    clubs: list(
      'Chicago Fire FC; Inter Miami CF; Whitecaps FC; LAFC; Charlotte FC; New York City FC; Portland Timbers; Toronto FC; New England; Philadelphia; Houston Dynamo; Orlando City; Sounders FC; FC Dallas; Nashville SC; Columbus Crew; D.C. United; SJ Earthquakes; Minnesota United; Austin FC; Real Salt Lake; Atlanta United; LA Galaxy; CF Montréal; San Diego FC; St. Louis CITY SC; FC Cincinnati; Red Bulls; Colorado Rapids; Sporting KC',
    ),
  },
];

/** Well-known abbreviations; every other club gets one from its name (always editable in the form). */
const knownShortNames: Record<string, string> = {
  'Manchester City': 'MCI',
  'Manchester United': 'MUN',
  'Newcastle United': 'NEW',
  'Nottingham Forest': 'NFO',
  'Aston Villa': 'AVL',
  'Crystal Palace': 'CRY',
  'Brighton & Hove Albion': 'BHA',
  'West Ham': 'WHU',
  'Leeds United': 'LEE',
  Tottenham: 'TOT',
  Wolverhampton: 'WOL',
  'West Bromwich Albion': 'WBA',
  'Queens Park Rangers': 'QPR',
  'Sheffield United': 'SHU',
  'Sheffield Wednesday': 'SHW',
  'FC Barcelona': 'BAR',
  'Real Madrid': 'RMA',
  'Atlético de Madrid': 'ATM',
  'Athletic Club': 'ATH',
  'Real Betis': 'BET',
  'Real Sociedad': 'RSO',
  'Real Sociedad B': 'RSB',
  'Rayo Vallecano': 'RAY',
  'Celta Fortuna': 'CEF',
  'Bayern Munich': 'FCB',
  'Borussia Dortmund': 'BVB',
  'Bayer Leverkusen': 'B04',
  'RB Leipzig': 'RBL',
  'Borussia Mönchengladbach': 'BMG',
  'Eintracht Frankfurt': 'SGE',
  'Eintracht Braunschweig': 'EBS',
  'Hamburger SV': 'HSV',
  'Union Berlin': 'FCU',
  '1. FC Köln': 'KOE',
  '1. FC Kaiserslautern': 'FCK',
  '1. FC Heidenheim': 'FCH',
  '1. FC Nürnberg': 'FCN',
  '1. FC Magdeburg': 'FCM',
  'FC St. Pauli': 'STP',
  'Lombardia FC': 'LOM',
  'Milano FC': 'MIL',
  'Juventus FC': 'JUV',
  'SSC Napoli': 'NAP',
  'AS Roma': 'ROM',
  'SS Lazio': 'LAZ',
  'Bergamo Calcio': 'BER',
  'Hellas Verona': 'VER',
  'Paris Saint-Germain': 'PSG',
  'Paris FC': 'PFC',
  OL: 'OL',
  OM: 'OM',
  LOSC: 'LOSC',
  'AS Monaco': 'ASM',
  'AS Saint-Étienne': 'ASSE',
  'SL Benfica': 'SLB',
  'FC Porto': 'FCP',
  'Sporting CP': 'SCP',
  'SC Braga': 'SCB',
  'Club Brugge': 'CLB',
  'Cercle Brugge': 'CER',
  'Inter Miami CF': 'MIA',
  'LA Galaxy': 'LAG',
  'New York City FC': 'NYC',
  'Red Bulls': 'NYRB',
  'Al Nassr': 'NAS',
  'Al Hilal': 'HIL',
  'Al Ahli': 'AHL',
  'Al Ittihad': 'ITT',
};

/** Prefixes and suffixes that say nothing about the club ("FC", "CF", "1."...). */
const noise = new Set([
  'FC',
  'CF',
  'SC',
  'AC',
  'AS',
  'RC',
  'RCD',
  'UD',
  'CD',
  'SD',
  'CA',
  'CE',
  'AD',
  'SS',
  'SSC',
  'US',
  'SL',
  'SV',
  'SK',
  'KV',
  'KRC',
  'KAA',
  'KVC',
  'RSC',
  'R',
  'D',
  'VFB',
  'VFL',
  'TSG',
  'BSC',
  'AFC',
  'OGC',
  'AJ',
  'CALCIO',
  'CLUB',
  'DE',
  'DA',
  'DEL',
  'LA',
  'LE',
  'THE',
  'AND',
  '&',
  '1',
  '04',
  '05',
  '07',
  '29',
  '38',
  '63',
  '96',
  '98',
  '1848',
  '1907',
]);

/** Abbreviation for the form: the known one, or 3 letters from the main words of the name. */
export function referenceShortName(name: string): string {
  const known = knownShortNames[name];
  if (known) return known;
  const words = name
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .toUpperCase()
    .replace(/[^A-Z0-9& ]/g, ' ')
    .split(' ')
    .filter((w) => w && !noise.has(w));
  if (words.length === 0) return name.slice(0, 3).toUpperCase();
  if (words.length === 1) return (words[0] ?? '').slice(0, 3);
  if (words.length === 2) return `${(words[0] ?? '').slice(0, 2)}${(words[1] ?? '')[0] ?? ''}`;
  return words
    .slice(0, 3)
    .map((w) => w[0])
    .join('');
}

/** Countries in the reference, in alphabetical order (pt-BR). */
export const referenceCountries = [...new Set(clubReference.map((l) => l.country))].sort((a, b) =>
  a.localeCompare(b, 'pt-BR'),
);
