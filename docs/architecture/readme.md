# Architektura systemu TupŻak

Architekturę systemu przedstawiono za pomocą [modelu C4](https://c4model.com/) na czterech poziomach szczegółowości. Diagramy są zapisane w formacie PlantUML (`diagrams/*.puml`); wersje SVG to wyrenderowane obrazy tych źródeł.

## C1 – Kontekst systemu

Kto korzysta z systemu i z jakimi systemami zewnętrznymi on współpracuje?

![Kontekst systemu](diagrams/c1-context.svg)

[Źródło PlantUML](diagrams/c1-context.puml)

## C2 – Kontenery

Z jakich aplikacji i magazynów danych składa się system?

![Kontenery](diagrams/c2-container.svg)

[Źródło PlantUML](diagrams/c2-container.puml)

## C3 – Komponenty

Z jakich komponentów składa się Backend API i jak ze sobą współpracują?

![Komponenty](diagrams/c3-component.svg)

[Źródło PlantUML](diagrams/c3-component.puml)

## C4 – Kod

Jakie klasy i interfejsy realizują funkcjonalność planera trasy?

![Diagram klas](diagrams/c4-code.svg)

[Źródło PlantUML](diagrams/c4-code.puml)
