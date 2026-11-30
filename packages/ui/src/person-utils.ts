/** How a player is shown everywhere: name, photo and the club defending now (crest), for quick recognition. */
export interface Person {
  name: string;
  photoUrl: string | null;
  club: string | null;
  crestUrl: string | null;
}

export type PersonOf = (participantId: string) => Person;

export const unknownPerson: Person = { name: 'Jogador', photoUrl: null, club: null, crestUrl: null };
