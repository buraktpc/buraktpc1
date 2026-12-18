// Words that must never appear as target or bonus words (offensive, vulgar,
// violent or otherwise inappropriate for a relaxing all-ages puzzle game).
export const BLOCK = {
  tr: `amk aq sik sike sikik sikiş siktir göt götü götlü yarak yarrak taşak taşşak meme memeler orospu piç pezevenk kahpe kaltak fahişe ibne gavat puşt dalyarak amcık amın sürtük şıllık oç bok boklu çük çüş seks sevişmek mastürbasyon tecavüz ırz katil öldür öldürmek leş gebermek geber intihar uyuşturucu esrar eroin kokain domal kerhane zina haysiyetsiz şerefsiz namussuz aptal salak gerizekalı mal dangalak hıyar öküz eşek ahmak budala kancık kıç ayı kürtaj herkül yahudi isa lan karı hıristiyan müslüman kürt ermeni rum çingene arap rus amin alo`
    .split(/\s+/),
  en: `ass arse anal anus bitch bastard boob boobs butt crap cock cum damn dick dildo fag fart fuck hell homo jerk kill killer nazi nude penis piss poop porn prick pube rape sex sexy shit slut spunk tit tits turd twat vagina whore wank drug drugs dead die died death murder suicide gun guns bomb kkk negro nigger nigga spic chink retard idiot stupid moron dumb sucker hate gay lesbian bra killed killing kills murdered shoot shot tom dean huh jew christ jesus`
    .split(/\s+/),
  de: `arsch arschloch fick ficken fotze hure huren nutte schlampe scheiße scheisse scheiß wichser wichsen schwanz pimmel titten möse muschi penis vagina sex sexy porno nazi nazis neger schwul tot töten mord mörder selbstmord drogen droge waffe bombe idiot dumm blöd depp trottel hölle kacke pisse spast mongo opfer kotzen hass jude juden`
    .split(/\s+/),
  es: `puta puto putas mierda joder coño polla pene vagina culo culos cabrón cabron marica maricón maricon pendejo pendeja verga chingar chinga follar zorra perra idiota estúpido estupido imbécil imbecil gilipollas sexo porno nazi negro matar muerte muerto suicidio droga drogas arma bomba odio diablo infierno mamar teta tetas pistola`
    .split(/\s+/),
  fr: `merde putain pute con conne connard connasse salope salaud bite couille couilles cul enculé encule foutre nique niquer pénis penis vagin sexe sexy porno nazi nègre negre pédé pede tuer meurtre mort suicide drogue arme bombe idiot débile debile crétin cretin enfer chier pisse haine juif`
    .split(/\s+/),
  it: `cazzo cazzi merda stronzo stronza puttana troia vaffanculo culo figa fica coglione coglioni minchia pene vagina sesso sexy porno nazi negro frocio uccidere morte morto suicidio droga arma bomba idiota stupido cretino inferno odio ebreo`
    .split(/\s+/),
  pt: `merda porra caralho puta puto foder foda cu cona pila pénis penis vagina sexo sexy porno nazi preto paneleiro viado matar morte morto suicídio suicidio droga arma bomba idiota estúpido estupido burro inferno ódio odio judeu`
    .split(/\s+/),
  nl: `kut kutje lul pik neuken klootzak hoer slet tering kanker godverdomme shit fuck penis vagina seks sexy porno nazi neger homo flikker doden dood moord zelfmoord drugs wapen bom idioot dom sukkel hel haat jood`
    .split(/\s+/),
  pl: `kurwa kurwy chuj huj pierdolić pierdole jebać jebac jebany dupa dupek cipa pizda kutas fiut suka szmata penis wagina seks porno nazista murzyn pedał pedal zabić zabic śmierć smierc samobójstwo narkotyk broń bron bomba idiota głupi glupi debil piekło pieklo nienawiść żyd zyd`
    .split(/\s+/),
};
