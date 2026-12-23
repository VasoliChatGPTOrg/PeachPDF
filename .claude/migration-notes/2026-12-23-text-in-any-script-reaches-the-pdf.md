# Text in any script reaches the PDF

Documents with an `id`, a form field, a producer or an attached file named in Cyrillic, Greek, Chinese or any other script outside Latin-1 are written instead
of being refused. `PdfAttachment.FileName` and `PdfEmbeddedFile.FileName` take such names.

A link to an address with letters outside ASCII is written as the URI a browser requests: percent-encoded, and with the host in its ASCII form.

**In a password-protected PDF the pictures, the attached files and the content drawn as a form (translucent content, form fields) were not encrypted.** Their
data stood in the file in plain text, and a reader could not show them. The addresses of links and bookmarks stood there in plain text too, and did not open. Write such
files again.

A check box or radio button whose value has letters outside ASCII now has a state named by its position and the value in `/Opt`. Before, a value in Latin-1
was the name of the state itself.
