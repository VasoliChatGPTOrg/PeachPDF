# Properties with the `-epub-` prefix

EPUB 3 books set their writing mode as `-epub-writing-mode`, often without the standard property. `VendorPropertyAliases` maps the prefixed names, and
`LegacyPropertyValues` the keywords only they have, in the parser: a declaration is stored under the standard name, so the cascade, `@supports` and the serialized style
see one property. A keyword is mapped only under a prefixed name; `text-orientation: vertical-right` stays invalid.
