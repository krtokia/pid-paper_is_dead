use super::*;
use ErrorKind::*;
use std::fs;

struct Stream(Vec<io::Result<u8>>);
impl Read for Stream {
    fn read(&mut self, buf: &mut [u8]) -> io::Result<usize> {
        buf[0] = self.0.remove(0)?;
        Ok(1)
    }
}

struct Short(Vec<u8>, usize);
impl Write for Short {
    fn write(&mut self, buf: &[u8]) -> io::Result<usize> {
        if self.0.len() == self.1 {
            return Err(StorageFull.into());
        }
        self.0.push(buf[0]);
        Ok(1)
    }
    fn flush(&mut self) -> io::Result<()> {
        Ok(())
    }
}

#[test]
fn partial_reads_and_retries() {
    let input = Stream(vec![
        Err(Interrupted.into()),
        Ok(97),
        Err(TimedOut.into()),
        Ok(98),
        Ok(99),
    ]);
    let mut output = Vec::new();
    let result = receive(input, &mut output, End::Count(3), IDLE).unwrap();
    assert_eq!(output, b"abc");
    assert_eq!(
        result,
        (
            3,
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad".into()
        )
    );
}

#[test]
fn short_writes_and_exact_boundary() {
    let mut input = &b"abcNEXT"[..];
    let mut output = Short(vec![], 3);
    receive(&mut input, &mut output, End::Count(3), IDLE).unwrap();
    assert_eq!(output.0, b"abc");
    assert_eq!(input, b"NEXT");
}

#[test]
fn failures() {
    assert_eq!(
        receive(&b"abc"[..], Short(vec![], 1), End::Count(3), IDLE)
            .unwrap_err()
            .kind(),
        StorageFull
    );
    assert_eq!(
        receive(&b"a"[..], io::sink(), End::Count(3), IDLE)
            .unwrap_err()
            .kind(),
        UnexpectedEof
    );
    assert_eq!(
        receive(io::empty(), io::sink(), End::Count(1), Duration::ZERO)
            .unwrap_err()
            .kind(),
        TimedOut
    );
}

#[test]
fn manual_requires_newline_data_and_live_port() {
    let finish = |data: &[u8]| {
        let (tx, rx) = mpsc::channel();
        tx.send(newline(data)).unwrap();
        End::Manual(rx)
    };
    let data = || Stream(vec![Ok(1), Err(TimedOut.into())]);
    assert_eq!(
        receive(data(), io::sink(), finish(b"\r\n"), IDLE)
            .unwrap()
            .0,
        1
    );
    assert!(receive(data(), io::sink(), finish(b"no newline"), IDLE).is_err());
    assert!(
        receive(
            Stream(vec![Err(TimedOut.into())]),
            io::sink(),
            finish(b"\n"),
            IDLE
        )
        .is_err()
    );
    assert!(receive(&b"x"[..], io::sink(), finish(b"\n"), IDLE).is_err());
}

#[test]
fn publication_and_verification() -> io::Result<()> {
    let dir = tempfile::tempdir()?;
    let path = dir.path().join("test.ps");
    let part = dir.path().join("test.ps.part");
    let reference = dir.path().join("ref");
    fs::write(&part, b"existing")?;
    assert!(publish(&path, |_| panic!()).is_err());
    assert_eq!(fs::read(&part)?, b"existing");
    fs::remove_file(&part)?;
    assert!(publish(&path, |_| Err(StorageFull.into())).is_err());
    assert!(!path.exists() && !part.exists());
    let result = publish(&path, |file| {
        let result = receive(&b"abc"[..], file, End::Count(3), IDLE)?;
        assert_eq!(fs::read(&part)?, b"abc");
        assert!(!path.exists());
        Ok(result)
    })?;
    assert!(!part.exists());
    assert!(publish(&path, |_| panic!()).is_err());
    fs::write(&reference, b"abc")?;
    assert_eq!(verify(&path, &reference)?, result);
    for bad in ["abd", "abcd"] {
        fs::write(&reference, bad)?;
        assert!(verify(&path, &reference).is_err());
    }
    fs::remove_file(&path)?;
    assert!(
        publish(&path, |file| {
            fs::write(&path, b"competitor")?;
            receive(&b"x"[..], file, End::Count(1), IDLE)
        })
        .is_err()
    );
    assert_eq!(fs::read(path)?, b"competitor");
    Ok(())
}

#[test]
fn syntax() {
    for s in ["", "0", "-1", "+1", "1.0", "18446744073709551616"] {
        assert!(size(s).is_err());
    }
    assert_eq!(size("manual").unwrap(), None);
    assert_eq!(size("001").unwrap(), Some(1));
}
