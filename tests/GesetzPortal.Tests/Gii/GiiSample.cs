namespace GesetzPortal.Tests.Gii;

/// <summary>Небольшой закон в формате gesetze-im-internet.de (gii-norm.dtd) для тестов парсера.</summary>
internal static class GiiSample
{
    public const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE dokumente SYSTEM "http://www.gesetze-im-internet.de/dtd/1.01/gii-norm.dtd">
        <dokumente builddate="20261015120000" doknr="BJNR001950896">
          <norm builddate="20261015120000" doknr="BJNR001950896">
            <metadaten>
              <jurabk>BGB</jurabk>
              <ausfertigung-datum manuell="ja">1896-08-18</ausfertigung-datum>
              <fundstelle typ="amtlich">
                <periodikum>RGBl</periodikum>
                <zitstelle>1896, 195</zitstelle>
              </fundstelle>
              <langue>Bürgerliches Gesetzbuch</langue>
              <standangabe checked="ja">
                <standtyp>Neuf</standtyp>
                <standkommentar>Neugefasst durch Bek. v. 2.1.2002 I 42</standkommentar>
              </standangabe>
            </metadaten>
            <textdaten><fussnoten><Content><P>Fußnote zum Gesetz</P></Content></fussnoten></textdaten>
          </norm>
          <norm builddate="20261015120000" doknr="BJNR001950896BJNG000002377">
            <metadaten>
              <jurabk>BGB</jurabk>
              <enbez>Inhaltsübersicht</enbez>
            </metadaten>
            <textdaten><text format="XML"><Content><P>Buch 1 Allgemeiner Teil ...</P></Content></text></textdaten>
          </norm>
          <norm builddate="20261015120000" doknr="BJNR001950896BJNG000102377">
            <metadaten>
              <jurabk>BGB</jurabk>
              <gliederungseinheit>
                <gliederungskennzahl>020</gliederungskennzahl>
                <gliederungsbez>Buch 2</gliederungsbez>
                <gliederungstitel>Recht der Schuldverhältnisse</gliederungstitel>
              </gliederungseinheit>
            </metadaten>
          </norm>
          <norm builddate="20261015120000" doknr="BJNR001950896BJNG000202377">
            <metadaten>
              <jurabk>BGB</jurabk>
              <gliederungseinheit>
                <gliederungskennzahl>020080</gliederungskennzahl>
                <gliederungsbez>Abschnitt 8</gliederungsbez>
                <gliederungstitel>Einzelne Schuldverhältnisse</gliederungstitel>
              </gliederungseinheit>
            </metadaten>
          </norm>
          <norm builddate="20261015120000" doknr="BJNR001950896BJNE053402377">
            <metadaten>
              <jurabk>BGB</jurabk>
              <enbez>§ 535</enbez>
              <titel format="parat">Inhalt und Hauptpflichten des Mietvertrags</titel>
            </metadaten>
            <textdaten>
              <text format="XML">
                <Content>
                  <P>(1) Durch den Mietvertrag wird der Vermieter verpflichtet, dem Mieter den Gebrauch
                     der Mietsache während der Mietzeit zu gewähren.<FnR ID="F1"/> Der Vermieter hat die
                     Mietsache dem Mieter in einem zum vertragsgemäßen Gebrauch geeigneten Zustand zu überlassen.</P>
                  <P>(2) Der Mieter ist verpflichtet, dem Vermieter die vereinbarte Miete zu entrichten.</P>
                </Content>
              </text>
              <fussnoten><Content><P>Fußnote</P></Content></fussnoten>
            </textdaten>
          </norm>
          <norm builddate="20261015120000" doknr="BJNR001950896BJNE057302377">
            <metadaten>
              <jurabk>BGB</jurabk>
              <enbez>§ 573</enbez>
              <titel format="parat">Ordentliche Kündigung des Vermieters</titel>
            </metadaten>
            <textdaten>
              <text format="XML">
                <Content>
                  <P>(1) Der Vermieter kann nur kündigen, wenn er ein berechtigtes Interesse an der
                     Beendigung des Mietverhältnisses hat. Die Kündigung zum Zwecke der Mieterhöhung ist ausgeschlossen.</P>
                  <P>(2) Ein berechtigtes Interesse des Vermieters liegt insbesondere vor, wenn
                     <DL Type="arabic">
                       <DT>1.</DT><DD Font="normal"><LA>der Mieter seine vertraglichen Pflichten schuldhaft nicht unerheblich verletzt hat,</LA></DD>
                       <DT>2.</DT><DD Font="normal"><LA>der Vermieter die Räume als Wohnung für sich benötigt.</LA></DD>
                     </DL>
                  </P>
                  <P>(2a) Weitere Gründe ergeben sich aus § 573a und § 242 BGB sowie aus § 7 Abs. 2 SGB II.</P>
                  <P>(3) Die Gründe sind im Kündigungsschreiben anzugeben (§ 573 Abs. 1 Satz 1).</P>
                </Content>
              </text>
            </textdaten>
          </norm>
          <norm builddate="20261015120000" doknr="BJNR001950896BJNE057402377">
            <metadaten>
              <jurabk>BGB</jurabk>
              <enbez>§§ 574 bis 576</enbez>
              <titel format="parat">(weggefallen)</titel>
            </metadaten>
            <textdaten><text format="XML"><Content><P>-</P></Content></text></textdaten>
          </norm>
          <norm builddate="20261015120000" doknr="BJNR001950896BJNE099902377">
            <metadaten>
              <jurabk>BGB</jurabk>
              <enbez>Anlage 1</enbez>
              <titel format="parat">Muster</titel>
            </metadaten>
            <textdaten>
              <text format="XML">
                <Content>
                  <table><tgroup cols="2"><colspec colname="c1"/><tbody>
                    <row><entry>Name</entry><entry>Wert &lt;1&gt;</entry></row>
                  </tbody></tgroup></table>
                </Content>
              </text>
            </textdaten>
          </norm>
        </dokumente>
        """;
}
